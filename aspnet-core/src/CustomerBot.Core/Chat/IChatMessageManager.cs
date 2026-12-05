using System;
using System.Threading.Tasks;
using Abp;
using Abp.Domain.Services;

namespace CustomerBot.Chat;

public interface IChatMessageManager : IDomainService
{
    Task SendMessageAsync(UserIdentifier sender, UserIdentifier receiver, string message);

    long Save(ChatMessage message);

    int GetUnreadMessageCount(UserIdentifier userIdentifier, UserIdentifier sender);

    Task<ChatMessage> FindMessageAsync(int id, long userId);
}

