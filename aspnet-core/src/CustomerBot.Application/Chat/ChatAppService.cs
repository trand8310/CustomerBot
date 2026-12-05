using System.Collections.Generic;
using Abp.Domain.Repositories;
using CustomerBot.Chat.Dto;
using System.Linq;
using System.Threading.Tasks;
using Abp;
using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Linq.Extensions;
using Abp.RealTime;
using Abp.Runtime.Session;
using Abp.Timing;
using Microsoft.EntityFrameworkCore;
using CustomerBot.Friendships.Cache;
using CustomerBot.Friendships.Dto;
using Abp.UI;

namespace CustomerBot.Chat;

[AbpAuthorize]
public class ChatAppService : CustomerBotAppServiceBase, IChatAppService
{
    private readonly IRepository<ChatMessage, long> _chatMessageRepository;
    private readonly IUserFriendsCache _userFriendsCache;
    private readonly IOnlineClientManager _onlineClientManager;
    private readonly IChatCommunicator _chatCommunicator;

    public ChatAppService(
        IRepository<ChatMessage, long> chatMessageRepository,
        IUserFriendsCache userFriendsCache,
        IOnlineClientManager onlineClientManager,
        IChatCommunicator chatCommunicator)
    {
        _chatMessageRepository = chatMessageRepository;
        _userFriendsCache = userFriendsCache;
        _onlineClientManager = onlineClientManager;
        _chatCommunicator = chatCommunicator;
    }

    [DisableAuditing]
    public async Task<GetUserChatFriendsWithSettingsOutput> GetUserChatFriendsWithSettings()
    {
        var userIdentifier = AbpSession.ToUserIdentifier();
        if (userIdentifier == null)
        {
            return new GetUserChatFriendsWithSettingsOutput();
        }

        var cacheItem = _userFriendsCache.GetCacheItem(userIdentifier);
        var friends = ObjectMapper.Map<List<FriendDto>>(cacheItem.Friends);

        foreach (var friend in friends)
        {
            friend.IsOnline = await _onlineClientManager.IsOnlineAsync(
                new UserIdentifier(friend.FriendTenantId, friend.FriendUserId)
            );
        }

        return new GetUserChatFriendsWithSettingsOutput
        {
            Friends = friends,
            ServerTime = Clock.Now
        };
    }

    [DisableAuditing]
    public async Task<ListResultDto<ChatMessageDto>> GetUserChatMessages(GetUserChatMessagesInput input)
    {
        if (input == null || input.UserId <= 0)
        {
            throw new UserFriendlyException("Invalid chat recipient.");
        }

        var userId = AbpSession.GetUserId();
        var tenantId = AbpSession.TenantId;
        var take = System.Math.Clamp(input.MaxResultCount, 1, 100);

        var messages = await _chatMessageRepository.GetAll()
            .Where(m => m.TenantId == tenantId &&
                        m.UserId == userId &&
                        m.TargetTenantId == input.TenantId &&
                        m.TargetUserId == input.UserId)
            .WhereIf(input.MinMessageId.HasValue, m => m.Id < input.MinMessageId.Value)
            .OrderByDescending(m => m.Id)
            .Take(take)
            .ToListAsync();

        messages.Reverse();

        return new ListResultDto<ChatMessageDto>(ObjectMapper.Map<List<ChatMessageDto>>(messages));
    }

    public async Task MarkAllUnreadMessagesOfUserAsRead(MarkAllUnreadMessagesOfUserAsReadInput input)
    {
        if (input == null || input.UserId <= 0)
        {
            throw new UserFriendlyException("Invalid chat recipient.");
        }

        var userId = AbpSession.GetUserId();
        var tenantId = AbpSession.TenantId;
        var userIdentifier = AbpSession.ToUserIdentifier();
        var friendIdentifier = input.ToUserIdentifier();

        if (userIdentifier == null ||
            (tenantId == input.TenantId && userId == input.UserId))
        {
            throw new UserFriendlyException("Invalid chat recipient.");
        }

        // Messages stored in the current user's tenant (received messages).
        var receivedMessages = await _chatMessageRepository.GetAll()
            .Where(m => m.TenantId == tenantId &&
                        m.UserId == userId &&
                        m.TargetTenantId == input.TenantId &&
                        m.TargetUserId == input.UserId &&
                        m.ReadState == ChatMessageReadState.Unread)
            .ToListAsync();

        foreach (var message in receivedMessages)
        {
            message.ChangeReadState(ChatMessageReadState.Read);
        }

        // The sender's copy is stored in the sender's tenant. Do not return early
        // when there are no received rows: the sender's read receipt still matters.
        using (CurrentUnitOfWork.SetTenantId(input.TenantId))
        {
            var sentMessages = await _chatMessageRepository.GetAll()
                .Where(m => m.TenantId == input.TenantId &&
                            m.UserId == input.UserId &&
                            m.TargetTenantId == tenantId &&
                            m.TargetUserId == userId &&
                            m.ReceiverReadState == ChatMessageReadState.Unread)
                .ToListAsync();

            foreach (var message in sentMessages)
            {
                message.ChangeReceiverReadState(ChatMessageReadState.Read);
            }
        }

        await CurrentUnitOfWork.SaveChangesAsync();

        _userFriendsCache.ResetUnreadMessageCount(userIdentifier, friendIdentifier);

        var onlineUserClients = await _onlineClientManager.GetAllByUserIdAsync(userIdentifier);
        if (onlineUserClients.Any())
        {
            await _chatCommunicator.SendAllUnreadMessagesOfUserReadToClients(onlineUserClients, friendIdentifier);
        }

        var onlineFriendClients = await _onlineClientManager.GetAllByUserIdAsync(friendIdentifier);
        if (onlineFriendClients.Any())
        {
            await _chatCommunicator.SendReadStateChangeToClients(onlineFriendClients, userIdentifier);
        }
    }
}
