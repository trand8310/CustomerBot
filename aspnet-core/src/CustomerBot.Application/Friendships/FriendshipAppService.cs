using System;
using System.Collections.Generic;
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
using CustomerBot.Authorization.Users.Profile;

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
    private readonly ProfileImageServiceFactory _profileImageServiceFactory;

    public FriendshipAppService(
        IFriendshipManager friendshipManager,
        IRepository<Friendship, long> friendshipRepository,
        IOnlineClientManager onlineClientManager,
        IChatCommunicator chatCommunicator,
        ITenantCache tenantCache,
        IChatFeatureChecker chatFeatureChecker,
        ProfileImageServiceFactory profileImageServiceFactory)
    {
        _friendshipManager = friendshipManager;
        _friendshipRepository = friendshipRepository;
        _onlineClientManager = onlineClientManager;
        _chatCommunicator = chatCommunicator;
        _tenantCache = tenantCache;
        _chatFeatureChecker = chatFeatureChecker;
        _profileImageServiceFactory = profileImageServiceFactory;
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
                    f.FriendTenantId == tenantId && f.State != FriendshipState.Rejected);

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
            // Load avatar data sequentially because the profile image service uses the current unit of work.
            var candidates = new List<FriendCandidateDto>();
            foreach (var user in users)
            {
                var identifier = new UserIdentifier(user.TenantId, user.Id);
                candidates.Add(new FriendCandidateDto
                {
                    UserId = user.Id,
                    TenantId = user.TenantId,
                    UserName = user.UserName,
                    DisplayName = user.GetDisplayName(),
                    TenantName = tenantName,
                    ProfilePictureId = user.ProfilePictureId,
                    ProfilePictureContent = await GetProfilePictureContentAsync(identifier),
                    IsOnline = await _onlineClientManager.IsOnlineAsync(identifier)
                });
            }

            return new PagedResultDto<FriendCandidateDto>(totalCount, candidates);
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

        var existingSource = await _friendshipManager.GetFriendshipOrNullAsync(userIdentifier, probableFriend);
        var existingTarget = await _friendshipManager.GetFriendshipOrNullAsync(probableFriend, userIdentifier);
        if (existingSource?.State == FriendshipState.Blocked || existingTarget?.State == FriendshipState.Blocked)
            throw new UserFriendlyException(L("UserIsBlocked"));
        if ((existingSource != null && existingSource.State != FriendshipState.Rejected) ||
            existingTarget?.State == FriendshipState.PendingIncoming ||
            existingTarget?.State == FriendshipState.PendingOutgoing)
            throw new UserFriendlyException(L("YouAlreadySentAFriendshipRequestToThisUser"));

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

        // Persist the direction of the invitation in each participant's tenant.
        var friendTenancyName = await GetTenancyNameAsync(probableFriend.TenantId);
        var sourceFriendship = existingSource ?? new Friendship(userIdentifier, probableFriend, friendTenancyName,
            probableFriendUser.UserName, probableFriendUser.ProfilePictureId, FriendshipState.PendingOutgoing);
        sourceFriendship.State = FriendshipState.PendingOutgoing;
        sourceFriendship.FriendUserName = probableFriendUser.UserName;
        sourceFriendship.FriendTenancyName = friendTenancyName;
        sourceFriendship.FriendProfilePictureId = probableFriendUser.ProfilePictureId;
        sourceFriendship.CreationTime = Abp.Timing.Clock.Now;
        if (existingSource == null)
            await _friendshipManager.CreateFriendshipAsync(sourceFriendship);
        else
            await _friendshipManager.UpdateFriendshipAsync(sourceFriendship);

        var userTenancyName = await GetTenancyNameAsync(user.TenantId);
        var targetFriendship = existingTarget ?? new Friendship(probableFriend, userIdentifier, userTenancyName,
            user.UserName, user.ProfilePictureId, FriendshipState.PendingIncoming);
        targetFriendship.State = FriendshipState.PendingIncoming;
        targetFriendship.FriendUserName = user.UserName;
        targetFriendship.FriendTenancyName = userTenancyName;
        targetFriendship.FriendProfilePictureId = user.ProfilePictureId;
        targetFriendship.CreationTime = Abp.Timing.Clock.Now;
        if (existingTarget == null)
            await _friendshipManager.CreateFriendshipAsync(targetFriendship);
        else
            await _friendshipManager.UpdateFriendshipAsync(targetFriendship);

        NotifyAfterCommit(async () =>
        {
            await _chatCommunicator.SendFriendshipRequestToClient(
                await _onlineClientManager.GetAllByUserIdAsync(probableFriend), targetFriendship, false,
                await _onlineClientManager.IsOnlineAsync(userIdentifier));
            await _chatCommunicator.SendFriendshipRequestToClient(
                await _onlineClientManager.GetAllByUserIdAsync(userIdentifier), sourceFriendship, true,
                await _onlineClientManager.IsOnlineAsync(probableFriend));
        });

        var sourceFriendshipRequest = ObjectMapper.Map<FriendDto>(sourceFriendship);
        sourceFriendshipRequest.ProfilePictureContent = await GetProfilePictureContentAsync(probableFriend);
        sourceFriendshipRequest.IsOnline = (await _onlineClientManager.GetAllByUserIdAsync(probableFriend)).Any();

        return sourceFriendshipRequest;
    }

    private async Task<string> GetProfilePictureContentAsync(UserIdentifier userIdentifier)
    {
        using (CurrentUnitOfWork.SetTenantId(userIdentifier.TenantId))
        using (var profileImageService = await _profileImageServiceFactory.Get(userIdentifier))
        {
            return await profileImageService.Object.GetProfilePictureContentForUser(userIdentifier);
        }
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
        var friendship = await _friendshipManager.GetFriendshipOrNullAsync(userIdentifier, friendIdentifier);
        if (friendship?.State != FriendshipState.Blocked)
            throw new UserFriendlyException("This friendship is not blocked.");
        friendship.State = FriendshipState.Accepted;
        await _friendshipManager.UpdateFriendshipAsync(friendship);
        NotifyAfterCommit(async () => await _chatCommunicator.SendUserStateChangeToClients(
            await _onlineClientManager.GetAllByUserIdAsync(userIdentifier), friendIdentifier, FriendshipState.Accepted));
    }

    public async Task AcceptFriendshipRequest(AcceptFriendshipRequestInput input)
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = new UserIdentifier(input.TenantId, input.UserId);
        _chatFeatureChecker.CheckChatFeatures(userIdentifier.TenantId, friendIdentifier.TenantId);
        await _friendshipManager.AcceptFriendshipRequestAsync(userIdentifier, friendIdentifier);
        NotifyPairStateAfterCommit(userIdentifier, friendIdentifier, FriendshipState.Accepted);
    }

    public async Task RejectFriendshipRequest(AcceptFriendshipRequestInput input)
    {
        var user = AbpSession.ToUserIdentifier();
        var friend = new UserIdentifier(input.TenantId, input.UserId);
        var incoming = await _friendshipManager.GetFriendshipOrNullAsync(user, friend);
        var outgoing = await _friendshipManager.GetFriendshipOrNullAsync(friend, user);
        if (incoming?.State != FriendshipState.PendingIncoming || outgoing?.State != FriendshipState.PendingOutgoing)
            throw new UserFriendlyException("There is no incoming friendship request to reject.");
        incoming.State = FriendshipState.Rejected;
        outgoing.State = FriendshipState.Rejected;
        await _friendshipManager.UpdateFriendshipAsync(incoming);
        await _friendshipManager.UpdateFriendshipAsync(outgoing);
        NotifyPairStateAfterCommit(user, friend, FriendshipState.Rejected);
    }

    public async Task CancelFriendshipRequest(AcceptFriendshipRequestInput input)
    {
        var user = AbpSession.ToUserIdentifier();
        var friend = new UserIdentifier(input.TenantId, input.UserId);
        var outgoing = await _friendshipManager.GetFriendshipOrNullAsync(user, friend);
        var incoming = await _friendshipManager.GetFriendshipOrNullAsync(friend, user);
        if (outgoing?.State != FriendshipState.PendingOutgoing || incoming?.State != FriendshipState.PendingIncoming)
            throw new UserFriendlyException("There is no outgoing friendship request to cancel.");
        using (CurrentUnitOfWork.SetTenantId(user.TenantId))
        {
            await _friendshipRepository.DeleteAsync(outgoing);
            await CurrentUnitOfWork.SaveChangesAsync();
        }
        using (CurrentUnitOfWork.SetTenantId(friend.TenantId))
        {
            await _friendshipRepository.DeleteAsync(incoming);
            await CurrentUnitOfWork.SaveChangesAsync();
        }
        NotifyAfterCommit(async () =>
        {
            await _chatCommunicator.SendUserDeletedToClients(await _onlineClientManager.GetAllByUserIdAsync(user), friend);
            await _chatCommunicator.SendUserDeletedToClients(await _onlineClientManager.GetAllByUserIdAsync(friend), user);
        });
    }

    private void NotifyPairStateAfterCommit(UserIdentifier user, UserIdentifier friend, FriendshipState state)
    {
        NotifyAfterCommit(async () =>
        {
            await _chatCommunicator.SendUserStateChangeToClients(await _onlineClientManager.GetAllByUserIdAsync(user), friend, state);
            await _chatCommunicator.SendUserStateChangeToClients(await _onlineClientManager.GetAllByUserIdAsync(friend), user, state);
        });
    }

    private void NotifyAfterCommit(Func<Task> notify)
    {
        CurrentUnitOfWork.Completed += (_, _) =>
        {
            try { Abp.Threading.AsyncHelper.RunSync(notify); }
            catch (Exception ex) { Logger.Warn("Unable to deliver friendship notification.", ex); }
        };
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
