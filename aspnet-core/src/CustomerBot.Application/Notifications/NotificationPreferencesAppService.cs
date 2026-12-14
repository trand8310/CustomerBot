using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp;
using Abp.Application.Services;
using Abp.Authorization;
using Abp.Configuration;
using Abp.Localization;
using Abp.Notifications;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Notifications.Dto;

namespace CustomerBot.Notifications;

public interface INotificationPreferencesAppService : IApplicationService
{
    Task<GetNotificationSettingsOutput> GetSettings();
    Task SaveSettings(UpdateNotificationSettingsInput input);
}

[AbpAuthorize]
public class NotificationPreferencesAppService(
    INotificationDefinitionManager definitions,
    INotificationSubscriptionManager subscriptions,
    ILocalizationContext localization) : CustomerBotAppServiceBase, INotificationPreferencesAppService
{
    public async Task<GetNotificationSettingsOutput> GetSettings()
    {
        var user = AbpSession.ToUserIdentifier();
        var available = await GetAvailable(user);
        var subscribed = (await subscriptions.GetSubscribedNotificationsAsync(user))
            .Where(subscription => subscription.EntityTypeName == null)
            .Select(subscription => subscription.NotificationName)
            .ToHashSet();

        return new GetNotificationSettingsOutput
        {
            ReceiveNotifications = await SettingManager.GetSettingValueAsync<bool>(NotificationSettingNames.ReceiveNotifications),
            Notifications = available.Select(definition => new NotificationSubscriptionWithDisplayNameDto
            {
                Name = definition.Name,
                DisplayName = Localize(definition.DisplayName) ?? definition.Name,
                Description = Localize(definition.Description),
                IsSubscribed = subscribed.Contains(definition.Name)
            }).ToList()
        };
    }

    public async Task SaveSettings(UpdateNotificationSettingsInput input)
    {
        var user = AbpSession.ToUserIdentifier();
        var changes = input.Notifications ?? [];
        var allowed = (await GetAvailable(user)).Select(definition => definition.Name).ToHashSet();
        // Validate the entire batch before any writes. Removing each name also rejects duplicates.
        if (changes.Any(item => item == null || !allowed.Remove(item.Name)))
            throw new UserFriendlyException(L("InvalidNotificationSubscription"));

        if (input.ReceiveNotifications.HasValue)
            await SettingManager.ChangeSettingForUserAsync(user, NotificationSettingNames.ReceiveNotifications,
                input.ReceiveNotifications.Value.ToString());

        foreach (var item in changes)
        {
            if (item.IsSubscribed)
                await subscriptions.SubscribeAsync(user, item.Name);
            else
                await subscriptions.UnsubscribeAsync(user, item.Name);
        }
    }

    private async Task<IEnumerable<NotificationDefinition>> GetAvailable(UserIdentifier user)
        => (await definitions.GetAllAvailableAsync(user)).Where(definition => definition.EntityType == null);

    private string Localize(ILocalizableString value)
        => value is LocalizableString key
            ? localization.LocalizationManager.GetSource(key.SourceName).GetStringOrNull(key.Name)
            : value?.Localize(localization);
}
