using System.Linq;
using System.Threading.Tasks;
using Abp.Notifications;
using CustomerBot.Authorization.Accounts;
using CustomerBot.Authorization.Accounts.Dto;
using CustomerBot.MultiTenancy;
using CustomerBot.Notifications;
using CustomerBot.Notifications.Dto;
using CustomerBot.Procurement;
using NSubstitute;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Notifications;

public class RegistrationNotificationTests : CustomerBotTestBase
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Self_registration_respects_both_notification_settings(bool receive, bool subscribed)
    {
        var tenant = AbpSession.TenantId;
        var preferences = Resolve<INotificationPreferencesAppService>();
        const string name = AppNotificationNames.NewUserRegistered;
        await preferences.SaveSettings(new UpdateNotificationSettingsInput
        {
            ReceiveNotifications = receive,
            Notifications = [new() { Name = name, IsSubscribed = subscribed }]
        });
        var title = (await preferences.GetSettings()).Notifications.Single(item => item.Name == name).DisplayName;

        AbpSession.UserId = null;
        var input = new RegisterInput
        {
            Name = "Registered reader", UserName = "reader", EmailAddress = "reader@example.com", Password = "Reader123!"
        };
        await Resolve<IAccountAppService>().Register(input);
        var published = UsingDbContext(context => context.Set<NotificationInfo>().Single(n => n.NotificationName == name));
        published.TenantIds.ShouldBe(tenant.ToString());
        published.UserIds.ShouldBeNullOrEmpty();
        published.Data.ShouldNotContain(input.UserName);
        published.Data.ShouldNotContain(input.EmailAddress);
        published.Data.ShouldNotContain(input.Password);

        // The test module disables background jobs. Distribute only this in-memory notification.
        await Resolve<INotificationDistributer>().DistributeAsync(published.Id);
        LoginAsDefaultTenantAdmin();
        var inbox = await Resolve<ProcurementInboxAppService>().GetRecent();
        if (receive && subscribed)
            inbox.Items.ShouldHaveSingleItem().Message.ShouldBe(title);
        else
            inbox.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task New_tenant_notification_targets_only_host_subscribers_and_omits_tenant_details()
    {
        var publisher = Substitute.For<INotificationPublisher>();
        var notifier = new AppNotifier(publisher);
        await notifier.NewTenantRegisteredAsync(new Tenant("TestCompany", "Test Company") { Id = 23 });

        await publisher.Received(1).PublishAsync(AppNotificationNames.NewTenantRegistered,
            Arg.Is<LocalizableMessageNotificationData>(data =>
                data.Message.Name == AppNotificationProvider.NewTenantRegisteredTitle &&
                !data.Properties.ContainsKey("tenancyName")),
            tenantIds: Arg.Is<int?[]>(ids => ids.Length == 1 && ids[0] == null));
    }
}
