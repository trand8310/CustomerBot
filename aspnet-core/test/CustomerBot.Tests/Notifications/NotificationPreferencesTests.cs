using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using CustomerBot.Notifications;
using CustomerBot.Notifications.Dto;
using CustomerBot.Users;
using CustomerBot.Users.Dto;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Notifications;

public class NotificationPreferencesTests : CustomerBotTestBase
{
    private const string Registration = AppNotificationNames.NewUserRegistered;

    [Fact]
    public async Task Saving_one_preference_preserves_other_preferences()
    {
        var service = Resolve<INotificationPreferencesAppService>();
        var item = (await service.GetSettings()).Notifications.Single(n => n.Name == Registration);
        item.DisplayName.ShouldNotBeNullOrWhiteSpace();
        item.DisplayName.ShouldNotBe(item.Name);
        await service.SaveSettings(new UpdateNotificationSettingsInput
        {
            ReceiveNotifications = true,
            Notifications = [new() { Name = Registration, IsSubscribed = true }]
        });
        await service.SaveSettings(new UpdateNotificationSettingsInput { ReceiveNotifications = false });
        var disabled = await service.GetSettings();
        disabled.ReceiveNotifications.ShouldBeFalse();
        disabled.Notifications.Single(n => n.Name == Registration).IsSubscribed.ShouldBeTrue();

        await service.SaveSettings(new UpdateNotificationSettingsInput
        {
            Notifications = [new() { Name = Registration, IsSubscribed = false }]
        });
        var updated = await service.GetSettings();
        updated.ReceiveNotifications.ShouldBeFalse();
        updated.Notifications.Single(n => n.Name == Registration).IsSubscribed.ShouldBeFalse();
    }

    [Fact]
    public async Task Settings_are_scoped_to_the_user_and_only_permitted_subscriptions_can_be_changed()
    {
        await Resolve<IUserAppService>().CreateAsync(new CreateUserDto
        {
            UserName = "reader", Name = "Reader", EmailAddress = "reader@example.com",
            Password = "Reader123", IsActive = true
        });
        var service = Resolve<INotificationPreferencesAppService>();
        await service.SaveSettings(new UpdateNotificationSettingsInput { ReceiveNotifications = false });

        LoginAsTenant("Default", "reader");
        var reader = await service.GetSettings();
        reader.ReceiveNotifications.ShouldBeTrue();
        reader.Notifications.Any(n => n.Name == Registration).ShouldBeFalse();
        await Should.ThrowAsync<UserFriendlyException>(() => service.SaveSettings(new UpdateNotificationSettingsInput
        {
            ReceiveNotifications = false,
            Notifications = [new() { Name = Registration, IsSubscribed = true }]
        }));
        (await service.GetSettings()).ReceiveNotifications.ShouldBeTrue();
    }

    [Theory]
    [InlineData("App.Procurement")]
    [InlineData(Registration)]
    public async Task Unknown_or_duplicate_names_reject_the_entire_batch(string name)
    {
        var service = Resolve<INotificationPreferencesAppService>();
        var initial = await service.GetSettings();
        var subscription = initial.Notifications.Single(n => n.Name == Registration);
        await Should.ThrowAsync<UserFriendlyException>(() => service.SaveSettings(new UpdateNotificationSettingsInput
        {
            ReceiveNotifications = !initial.ReceiveNotifications,
            Notifications = [
                new() { Name = Registration, IsSubscribed = !subscription.IsSubscribed },
                new() { Name = name, IsSubscribed = false }
            ]
        }));
        var unchanged = await service.GetSettings();
        unchanged.ReceiveNotifications.ShouldBe(initial.ReceiveNotifications);
        unchanged.Notifications.Single(n => n.Name == Registration).IsSubscribed.ShouldBe(subscription.IsSubscribed);
    }
}
