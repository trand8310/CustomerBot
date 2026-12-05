using System;
using System.Linq;
using System.Threading.Tasks;
using Abp;
using Abp.Domain.Repositories;
using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Linq.Extensions;
using Abp.Extensions;
using Abp.MultiTenancy;
using Abp.RealTime;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Authorization.Users;
using Microsoft.EntityFrameworkCore;
using CustomerBot.Chat;
using CustomerBot.Friendships.Dto;

namespace CustomerBot.Friendships;

[AbpAuthorize]
public class FriendshipAppService : CustomerBotAppServiceBase, IFriendshipAppService
{
    private readonly IFriendshipManager _friendshipManager;
    private readonly IRepository<Friendship, long> _friendshipRepository;
    private readonly IOnlineClientManager _onlineClientManager;
    private readonly IChatCommunicator _chatCommunicator;
    private readonly ITenantCache _tenantCache;
    private readonly IChatFeatureChecker _chatFeatureChecker;

    public FriendshipAppService(
        IFriendshipManager friendshipManager,
        IRepository<Friendship, long> friendshipRepository,
        IOnlineClientManager onlineClientManager,
        IChatCommunicator chatCommunicator,
        ITenantCache tenantCache,
        IChatFeatureChecker chatFeatureChecker)
    {
        _friendshipManager = friendshipManager;
        _friendshipRepository = friendshipRepository;
        _onlineClientManager = onlineClientManager;
        _chatCommunicator = chatCommunicator;
        _tenantCache = tenantCache;
        _chatFeatureChecker = chatFeatureChecker;
    }

    [DisableAuditing]
    public async Task<PagedResultDto<FriendCandidateDto>> FindNonFriends(FindNonFriendsInput input)
    {
        input ??= new FindNonFriendsInput();
        var currentUser = AbpSession.ToUserIdentifier();
        if (currentUser == null)
        {
            throw new UserFriendlyException("A logged-in user is required.");
        }

        var tenantId = currentUser.TenantId;

        // Only list users when chat is enabled for the current tenant.
        _chatFeatureChecker.CheckChatFeatures(tenantId, tenantId);

        var keyword = input.Filter?.Trim();
        var pageSize = Math.Clamp(input.MaxResultCount, 1, 100);
        var skipCount = Math.Max(0, input.SkipCount);

        // Friendship records are stored from each participant's perspective.
        // RemoveFriend deletes only the current user's record, so only that
        // direction should be used when deciding whether this user has a friend.
        // NOT EXISTS avoids loading all friend IDs and building a large SQL IN clause.
        using (CurrentUnitOfWork.SetTenantId(tenantId))
        {
            var currentUserFriendships = _friendshipRepository.GetAll()
                .Where(f => f.TenantId == tenantId &&
                    f.UserId == currentUser.UserId &&
                    f.FriendTenantId == tenantId);

            var query = UserManager.Users
                .AsNoTracking()
                .Where(u => u.Id != currentUser.UserId && u.IsActive)
                .Where(u => !currentUserFriendships.Any(f => f.FriendUserId == u.Id))
                .WhereIf(!keyword.IsNullOrWhiteSpace(), u =>
                    (u.Name != null && u.Name.Contains(keyword)) ||
                    (u.Surname != null && u.Surname.Contains(keyword)) ||
                    u.UserName.Contains(keyword) ||
                    (u.EmailAddress != null && u.EmailAddress.Contains(keyword)));

            var totalCount = await query.CountAsync();
            var users = await query
                .OrderBy(u => u.Name)
                .ThenBy(u => u.Surname)
                .ThenBy(u => u.UserName)
                .PageBy(skipCount, pageSize)
                .ToListAsync();

            var tenantName = await GetTenancyNameAsync(tenantId);
            var candidates = await Task.WhenAll(users.Select(async user => new FriendCandidateDto
            {
                UserId = user.Id,
                TenantId = user.TenantId,
                UserName = user.UserName,
                DisplayName = user.GetDisplayName(),
                TenantName = tenantName,
                ProfilePictureId = user.ProfilePictureId,
                IsOnline = await _onlineClientManager.IsOnlineAsync(
                    new UserIdentifier(user.TenantId, user.Id))
            }));

            return new PagedResultDto<FriendCandidateDto>(totalCount, candidates.ToList());
        }
    }

    public async Task<FriendDto> CreateFriendshipRequest(CreateFriendshipRequestInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var probableFriend = new UserIdentifier(input.TenantId, input.UserId);

        if (userIdentifier.UserId == probableFriend.UserId && userIdentifier.TenantId == probableFriend.TenantId)
        {
            throw new UserFriendlyException(L("YouCannotBeFriendWithYourself"));
        }

        _chatFeatureChecker.CheckChatFeatures(userIdentifier.TenantId, probableFriend.TenantId);

        if (await _friendshipManager.GetFriendshipOrNullAsync(userIdentifier, probableFriend) != null)
        {
            throw new UserFriendlyException(L("YouAlreadySentAFriendshipRequestToThisUser"));
        }

        var user = await UserManager.FindByIdAsync(AbpSession.GetUserId().ToString());
        if (user == null)
        {
            throw new UserFriendlyException(L("UserNotFound"));
        }

        User probableFriendUser;
        using (CurrentUnitOfWork.SetTenantId(input.TenantId))
        {
            probableFriendUser = await UserManager.FindByIdAsync(input.UserId.ToString());
        }

        if (probableFriendUser == null || !probableFriendUser.IsActive)
        {
            throw new UserFriendlyException(L("ThereIsNoUserRegisteredWithNameOrEmail{0}", input.UserId));
        }

        // Friend requester
        var friendTenancyName = await GetTenancyNameAsync(probableFriend.TenantId);
        var sourceFriendship = new Friendship(userIdentifier, probableFriend, friendTenancyName,
            probableFriendUser.UserName, probableFriendUser.ProfilePictureId, FriendshipState.Accepted);
        await _friendshipManager.CreateFriendshipAsync(sourceFriendship);

        // Target friend
        var userTenancyName = await GetTenancyNameAsync(user.TenantId);
        var targetFriendship = new Friendship(probableFriend, userIdentifier, userTenancyName, user.UserName,
            user.ProfilePictureId, FriendshipState.Accepted);

        if (await _friendshipManager.GetFriendshipOrNullAsync(probableFriend, userIdentifier) == null)
        {
            await _friendshipManager.CreateFriendshipAsync(targetFriendship);

            var clients = await _onlineClientManager.GetAllByUserIdAsync(probableFriend);
            if (clients.Any())
            {
                var isFriendOnline = await _onlineClientManager.IsOnlineAsync(sourceFriendship.ToUserIdentifier());
                await _chatCommunicator.SendFriendshipRequestToClient(clients, targetFriendship, false,
                    isFriendOnline);
            }
        }

        var senderClients = await _onlineClientManager.GetAllByUserIdAsync(userIdentifier);
        if (senderClients.Any())
        {
            var isFriendOnline = await _onlineClientManager.IsOnlineAsync(targetFriendship.ToUserIdentifier());
            await _chatCommunicator.SendFriendshipRequestToClient(senderClients, sourceFriendship, true,
                isFriendOnline);
        }

        var sourceFriendshipRequest = ObjectMapper.Map<FriendDto>(sourceFriendship);
        sourceFriendshipRequest.IsOnline = (await _onlineClientManager.GetAllByUserIdAsync(probableFriend)).Any();

        return sourceFriendshipRequest;
    }

    private async Task<string> GetTenancyNameAsync(int? tenantId)
    {
        if (tenantId.HasValue)
        {
            var tenant = await _tenantCache.GetAsync(tenantId.Value);
            return tenant.TenancyName;
        }

        return null;
    }

    public async Task<FriendDto> CreateFriendshipWithDifferentTenant(CreateFriendshipWithDifferentTenantInput input)
    {
        var probableFriend = await GetUserIdentifier(input.TenancyName, input.UserName);
        return await CreateFriendshipRequest(new CreateFriendshipRequestInput
        {
            TenantId = probableFriend.TenantId,
            UserId = probableFriend.UserId
        });
    }

    public async Task<FriendDto> CreateFriendshipForCurrentTenant(CreateFriendshipForCurrentTenantInput input)
    {
        using (CurrentUnitOfWork.SetTenantId(AbpSession.TenantId))
        {
            var user = await UserManager.FindByNameOrEmailAsync(input.UserName);
            if (user == null)
            {
                throw new UserFriendlyException(L("ThereIsNoUserRegisteredWithNameOrEmail{0}", input.UserName));
            }

            var probableFriend = user.ToUserIdentifier();

            return await CreateFriendshipRequest(new CreateFriendshipRequestInput
            {
                TenantId = probableFriend.TenantId,
                UserId = probableFriend.UserId
            });
        }

    }

    public async Task BlockUser(BlockUserInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = new UserIdentifier(input.TenantId, input.UserId);
        await _friendshipManager.BanFriendAsync(userIdentifier, friendIdentifier);

        var clients = await _onlineClientManager.GetAllByUserIdAsync(userIdentifier);
        if (clients.Any())
        {
            await _chatCommunicator.SendUserStateChangeToClients(clients, friendIdentifier,
                FriendshipState.Blocked);
        }
    }

    public async Task UnblockUser(UnblockUserInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = new UserIdentifier(input.TenantId, input.UserId);
        await _friendshipManager.AcceptFriendshipRequestAsync(userIdentifier, friendIdentifier);

        var clients = await _onlineClientManager.GetAllByUserIdAsync(userIdentifier);
        if (clients.Any())
        {
            await _chatCommunicator.SendUserStateChangeToClients(clients, friendIdentifier,
                FriendshipState.Accepted);
        }
    }

    public async Task AcceptFriendshipRequest(AcceptFriendshipRequestInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = new UserIdentifier(input.TenantId, input.UserId);
        await _friendshipManager.AcceptFriendshipRequestAsync(userIdentifier, friendIdentifier);

        var clients = await _onlineClientManager.GetAllByUserIdAsync(userIdentifier);
        if (clients.Any())
        {
            await _chatCommunicator.SendUserStateChangeToClients(clients, friendIdentifier,
                FriendshipState.Blocked);
        }
    }

    private async Task<UserIdentifier> GetUserIdentifier(string tenancyName, string userName)
    {
        int? tenantId = null;

        await CheckFeatures(tenancyName);

        if (!tenancyName.IsNullOrEmpty())
        {
            using (CurrentUnitOfWork.SetTenantId(null))
            {
                var tenant = await TenantManager.FindByTenancyNameAsync(tenancyName);
                if (tenant == null)
                {
                    throw new UserFriendlyException(L("ThereIsNoTenantDefinedWithName{0}", tenancyName));
                }

                tenantId = tenant.Id;
            }
        }

        using (CurrentUnitOfWork.SetTenantId(tenantId))
        {
            var user = await UserManager.FindByNameOrEmailAsync(userName);
            if (user == null)
            {
                throw new UserFriendlyException(L("ThereIsNoUserRegisteredWithNameOrEmail{0}", userName));
            }

            return user.ToUserIdentifier();
        }
    }

    private async Task CheckFeatures(string tenancyName)
    {
        if (AbpSession.TenantId == null)
        {
            return;
        }

        var tenantToTenantAllowed = await FeatureChecker.IsEnabledAsync
            ("App.ChatFeature.TenantToTenant");

        var tenantToHostAllowed = await FeatureChecker.IsEnabledAsync
            ("App.ChatFeature.TenantToHost");

        if (tenancyName.IsNullOrEmpty())
        {
            if (!tenantToHostAllowed)
            {
                throw new UserFriendlyException(L("TenantToHostChatIsNotEnabled"));
            }
        }
        else
        {
            if (!tenantToTenantAllowed)
            {
                throw new UserFriendlyException(L("TenantToTenantChatIsNotEnabled"));
            }
        }
    }

    public async Task RemoveFriend(RemoveFriendInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = new UserIdentifier(input.TenantId, input.UserId);
        await _friendshipManager.RemoveFriendAsync(userIdentifier, friendIdentifier);
    }
}
