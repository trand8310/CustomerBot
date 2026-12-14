using Abp.Authorization;
using Abp.Localization;
using Abp.Notifications;
using CustomerBot.Authorization;

namespace CustomerBot.Notifications;

public class AppNotificationProvider : NotificationProvider
{
    public const string NewUserRegisteredTitle = "NewUserRegisteredNotificationDefinition";
    public const string NewTenantRegisteredTitle = "NewTenantRegisteredNotificationDefinition";

    public override void SetNotifications(INotificationDefinitionContext context)
    {
        context.Manager.Add(
            new NotificationDefinition(
                AppNotificationNames.NewUserRegistered,
                displayName: L(NewUserRegisteredTitle),
                permissionDependency: new SimplePermissionDependency(AppPermissions.Pages_Administration_Users)
                )
            );

        context.Manager.Add(
            new NotificationDefinition(
                AppNotificationNames.NewTenantRegistered,
                displayName: L(NewTenantRegisteredTitle),
                permissionDependency: new SimplePermissionDependency(AppPermissions.Pages_Tenants)
                )
            );
    }

    private static ILocalizableString L(string name)
    {
        return new LocalizableString(name, CustomerBotConsts.LocalizationSourceName);
    }
}

