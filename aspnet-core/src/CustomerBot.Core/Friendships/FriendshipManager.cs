using Abp;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using System;
using System.Threading.Tasks;

namespace CustomerBot.Friendships;

public class FriendshipManager : CustomerBotDomainServiceBase, IFriendshipManager
{
    private readonly IRepository<Friendship, long> _friendshipRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public FriendshipManager(
        IRepository<Friendship, long> friendshipRepository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _friendshipRepository = friendshipRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task CreateFriendshipAsync(Friendship friendship)
    {
        await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            if (friendship.TenantId == friendship.FriendTenantId &&
                friendship.UserId == friendship.FriendUserId)
            {
                throw new UserFriendlyException(L("YouCannotBeFriendWithYourself"));
            }

            using (CurrentUnitOfWork.SetTenantId(friendship.TenantId))
            {
                await _friendshipRepository.InsertAsync(friendship);
                await CurrentUnitOfWork.SaveChangesAsync();
            }
        });
    }

    public async Task UpdateFriendshipAsync(Friendship friendship)
    {
        await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            using (CurrentUnitOfWork.SetTenantId(friendship.TenantId))
            {
                await _friendshipRepository.UpdateAsync(friendship);
                await CurrentUnitOfWork.SaveChangesAsync();
            }
        });
    }

    public async Task<Friendship> GetFriendshipOrNullAsync(UserIdentifier user, UserIdentifier probableFriend)
    {
        return await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            using (CurrentUnitOfWork.SetTenantId(user.TenantId))
            {
                return await _friendshipRepository.FirstOrDefaultAsync(friendship =>
                    friendship.UserId == user.UserId &&
                    friendship.TenantId == user.TenantId &&
                    friendship.FriendUserId == probableFriend.UserId &&
                    friendship.FriendTenantId == probableFriend.TenantId);
            }
        });
    }

    public async Task BanFriendAsync(UserIdentifier userIdentifier, UserIdentifier probableFriend)
    {
        await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            var friendship = (await GetFriendshipOrNullAsync(userIdentifier, probableFriend));
            if (friendship == null)
            {
                throw new Exception("Friendship does not exist between " + userIdentifier + " and " + probableFriend);
            }

            if (friendship.State == FriendshipState.Blocked)
                return;
            if (friendship.State != FriendshipState.Accepted)
                throw new UserFriendlyException("Only accepted friendships can be blocked.");

            friendship.State = FriendshipState.Blocked;
            await UpdateFriendshipAsync(friendship);
        });
    }

    public async Task RemoveFriendAsync(UserIdentifier userIdentifier, UserIdentifier probableFriend)
    {
        await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            var friendship = (await GetFriendshipOrNullAsync(userIdentifier, probableFriend));
            if (friendship == null)
            {
                throw new Exception("Friendship does not exist between " + userIdentifier + " and " + probableFriend);
            }

            if (friendship.State == FriendshipState.PendingIncoming || friendship.State == FriendshipState.PendingOutgoing)
                throw new UserFriendlyException("Please reject or cancel the pending friendship request first.");

            using (CurrentUnitOfWork.SetTenantId(userIdentifier.TenantId))
            {
                await _friendshipRepository.DeleteAsync(friendship);
                await CurrentUnitOfWork.SaveChangesAsync();
            }
        });
    }

    public async Task AcceptFriendshipRequestAsync(UserIdentifier userIdentifier, UserIdentifier probableFriend)
    {
        await _unitOfWorkManager.WithUnitOfWorkAsync(async () =>
        {
            var friendship = (await GetFriendshipOrNullAsync(userIdentifier, probableFriend));
            if (friendship == null)
            {
                throw new Exception("Friendship does not exist between " + userIdentifier + " and " + probableFriend);
            }

            var reverse = await GetFriendshipOrNullAsync(probableFriend, userIdentifier);
            if (friendship.State == FriendshipState.Accepted && reverse?.State == FriendshipState.Accepted)
                return;

            // Only the recipient can approve a request, and both directions must match.
            if (friendship.State != FriendshipState.PendingIncoming || reverse?.State != FriendshipState.PendingOutgoing)
                throw new UserFriendlyException("There is no incoming friendship request to accept.");

            friendship.State = FriendshipState.Accepted;
            reverse.State = FriendshipState.Accepted;
            await UpdateFriendshipAsync(friendship);
            await UpdateFriendshipAsync(reverse);
        });
    }
}

