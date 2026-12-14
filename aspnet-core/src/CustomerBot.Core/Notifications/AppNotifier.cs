using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Abp;
using Abp.Localization;
using Abp.Notifications;
using CustomerBot.Authorization.Users;
using CustomerBot.MultiTenancy;

namespace CustomerBot.Notifications;

public class AppNotifier : CustomerBotDomainServiceBase, IAppNotifier
{
    private readonly INotificationPublisher _notificationPublisher;

    public AppNotifier(INotificationPublisher notificationPublisher)
    {
        _notificationPublisher = notificationPublisher;
    }

    public async Task WelcomeToTheApplicationAsync(User user)
    {
        await _notificationPublisher.PublishAsync(
            AppNotificationNames.WelcomeToTheApplication,
            new MessageNotificationData(L("WelcomeToTheApplicationNotificationMessage")),
            severity: NotificationSeverity.Success,
            userIds: new[] { user.ToUserIdentifier() }
        );
    }

    public Task NewUserRegisteredAsync(User user) =>
        _notificationPublisher.PublishAsync(AppNotificationNames.NewUserRegistered,
            RegistrationTitle(AppNotificationProvider.NewUserRegisteredTitle), tenantIds: [user.TenantId]);

    public Task NewTenantRegisteredAsync(Tenant tenant) =>
        _notificationPublisher.PublishAsync(AppNotificationNames.NewTenantRegistered,
            RegistrationTitle(AppNotificationProvider.NewTenantRegisteredTitle), tenantIds: [null]);

    private static LocalizableMessageNotificationData RegistrationTitle(string key) =>
        new(new LocalizableString(key, CustomerBotConsts.LocalizationSourceName));

    public async Task GdprDataPrepared(UserIdentifier user, Guid binaryObjectId)
    {
        var notificationData = new LocalizableMessageNotificationData(
            new LocalizableString(
                "GdprDataPreparedNotificationMessage",
                CustomerBotConsts.LocalizationSourceName
            )
        );

        notificationData["binaryObjectId"] = binaryObjectId;

        await _notificationPublisher.PublishAsync(AppNotificationNames.GdprDataPrepared, notificationData,
            userIds: new[] { user });
    }

    //This is for test purposes
    public async Task SendMessageAsync(UserIdentifier user, string message,
        NotificationSeverity severity = NotificationSeverity.Info)
    {
        await _notificationPublisher.PublishAsync(
            AppNotificationNames.SimpleMessage,
            new MessageNotificationData(message),
            severity: severity,
            userIds: new[] { user }
        );
    }

    public async Task SendMessageAsync(string notificationName, string message, UserIdentifier[] userIds = null,
        NotificationSeverity severity = NotificationSeverity.Info)
    {
        var tenants = NotificationPublisher.AllTenants;
        await _notificationPublisher.PublishAsync(
            notificationName: notificationName,
            new MessageNotificationData(message),
            severity: severity,
            userIds: userIds
        );
    }

    public Task SendMessageAsync(UserIdentifier user, LocalizableString localizableMessage,
        IDictionary<string, object> localizableMessageData = null,
        NotificationSeverity severity = NotificationSeverity.Info)
    {
        return SendNotificationAsync(AppNotificationNames.SimpleMessage, user, localizableMessage,
            localizableMessageData, severity);
    }

    protected async Task SendNotificationAsync(string notificationName, UserIdentifier user,
        LocalizableString localizableMessage, IDictionary<string, object> localizableMessageData = null,
        NotificationSeverity severity = NotificationSeverity.Info)
    {
        var notificationData = new LocalizableMessageNotificationData(localizableMessage);
        if (localizableMessageData != null)
        {
            foreach (var pair in localizableMessageData)
            {
                notificationData[pair.Key] = pair.Value;
            }
        }

        await _notificationPublisher.PublishAsync(notificationName, notificationData, severity: severity,
            userIds: new[] { user });
    }

    public Task TenantsMovedToEdition(UserIdentifier user, string sourceEditionName, string targetEditionName)
    {
        return SendNotificationAsync(AppNotificationNames.TenantsMovedToEdition, user,
            new LocalizableString(
                "TenantsMovedToEditionNotificationMessage",
                CustomerBotConsts.LocalizationSourceName
            ),
            new Dictionary<string, object>
            {
                    {"sourceEditionName", sourceEditionName},
                    {"targetEditionName", targetEditionName}
            });
    }

    public Task<TResult> TenantsMovedToEdition<TResult>(UserIdentifier argsUser, int sourceEditionId,
        int targetEditionId)
    {
        throw new NotImplementedException();
    }

    public Task SomeUsersCouldntBeImported(UserIdentifier user, string fileToken, string fileType, string fileName)
    {
        return SendNotificationAsync(AppNotificationNames.DownloadInvalidImportUsers, user,
            new LocalizableString(
                "ClickToSeeInvalidUsers",
                CustomerBotConsts.LocalizationSourceName
            ),
            new Dictionary<string, object>
            {
                    { "fileToken", fileToken },
                    { "fileType", fileType },
                    { "fileName", fileName }
            });
    }

    public async Task SendMassNotificationAsync(string message, UserIdentifier[] userIds = null,
         NotificationSeverity severity = NotificationSeverity.Info,
        Type[] targetNotifiers = null
    )
    {
        await _notificationPublisher.PublishAsync(
            AppNotificationNames.MassNotification,
            new MessageNotificationData(message),
            severity: severity,
            userIds: userIds,
            targetNotifiers: targetNotifiers
        );
    }
}

