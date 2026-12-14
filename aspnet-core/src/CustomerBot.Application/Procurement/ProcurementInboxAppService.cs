using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Notifications;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Notifications;

namespace CustomerBot.Procurement;

[AbpAuthorize]
public class ProcurementInboxAppService : CustomerBotAppServiceBase
{
    private readonly IUserNotificationManager _notifications;

    public ProcurementInboxAppService(IUserNotificationManager notifications) => _notifications = notifications;

    public async Task<InboxDto> GetRecent()
    {
        var user = AbpSession.ToUserIdentifier();
        var items = await _notifications.GetUserNotificationsAsync(user, maxResultCount: 30);
        var unread = await _notifications.GetUserNotificationCountAsync(user, UserNotificationState.Unread);
        return new InboxDto
        {
            Unread = unread,
            Items = items.Select(item => new InboxItemDto
            {
                Id = item.Id, State = item.State.ToString(), At = item.Notification.CreationTime,
                Message = item.Notification.NotificationName switch
                {
                    AppNotificationNames.NewUserRegistered => L(AppNotificationProvider.NewUserRegisteredTitle),
                    AppNotificationNames.NewTenantRegistered => L(AppNotificationProvider.NewTenantRegisteredTitle),
                    _ => item.Notification.Data is MessageNotificationData message ? message.Message : "通知"
                },
                Path = item.Notification.Data?.Properties?.TryGetValue("Path", out var path) == true ? path?.ToString() : null
            }).ToList()
        };
    }

    public async Task MarkRead(Guid id)
    {
        var item = await _notifications.GetUserNotificationAsync(AbpSession.TenantId, id);
        if (item == null || item.UserId != AbpSession.GetUserId())
            throw new UserFriendlyException("通知不存在。");
        await _notifications.UpdateUserNotificationStateAsync(AbpSession.TenantId, id, UserNotificationState.Read);
    }

    public Task MarkAllRead() => _notifications.UpdateAllUserNotificationStatesAsync(
        AbpSession.ToUserIdentifier(), UserNotificationState.Read);
}

public class InboxDto
{
    public int Unread { get; set; }
    public List<InboxItemDto> Items { get; set; } = [];
}

public class InboxItemDto
{
    public Guid Id { get; set; }
    public string State { get; set; }
    public DateTime At { get; set; }
    public string Message { get; set; }
    public string Path { get; set; }
}
