using System.Threading.Tasks;
using Abp.Authorization;
using Abp.Configuration;
using Abp.Net.Mail;
using Abp.Runtime.Security;
using Abp.UI;
using CustomerBot.Configuration;
using CustomerBot.Configuration.Host;
using CustomerBot.Configuration.Tenants;
using CustomerBot.Configuration.Tenants.Dto;
using CustomerBot.Configuration.Dto;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Authentication;

public class SystemSettingsTests : CustomerBotTestBase
{
    [Fact]
    public async Task Tenant_login_mode_starts_with_auto_even_when_host_requires_captcha()
    {
        LoginAsHostAdmin();
        var service = Resolve<IHostSettingsAppService>();
        (await service.GetLoginAndEmailSettings()).LoginCaptchaMode.ShouldBe("auto");
        foreach (var mode in new[] { "disabled", "enabled", "auto" })
        {
            await service.ChangeLoginCaptcha(new CaptchaModeInput { Mode = mode });
            (await LoginCaptchaMode.GetAsync(Resolve<ISettingManager>())).ShouldBe(mode);
        }
        await service.ChangeLoginCaptcha(new CaptchaModeInput { Mode = "enabled" });
        LoginAsDefaultTenantAdmin();
        var tenant = Resolve<ITenantSettingsAppService>();
        (await tenant.GetLoginAndEmailSettings()).LoginCaptchaMode.ShouldBe("auto");
        await tenant.ChangeLoginCaptcha(new CaptchaModeInput { Mode = "disabled" });
        (await tenant.GetLoginAndEmailSettings()).LoginCaptchaMode.ShouldBe("disabled");
        LoginAsHostAdmin();
        (await service.GetLoginAndEmailSettings()).LoginCaptchaMode.ShouldBe("enabled");
    }

    [Fact]
    public async Task Mail_secret_is_write_only_and_not_reused_on_another_server()
    {
        LoginAsHostAdmin();
        var service = Resolve<IHostSettingsAppService>();
        var mail = new EmailSettingsEditDto
        {
            DefaultFromAddress = "sender@example.test", DefaultFromDisplayName = "Sender",
            SmtpHost = "smtp.example.test", SmtpPort = 465, SmtpUserName = "sender",
            SmtpPassword = "test-only", SmtpEnableSsl = true, SmtpUseAuthentication = true
        };
        await service.SaveEmail(mail);
        var settings = await service.GetLoginAndEmailSettings();
        settings.Email.HasPassword.ShouldBeTrue();
        settings.Email.SmtpPassword.ShouldBeNull();
        mail.SmtpPassword = "";
        mail.DefaultFromDisplayName = "New name";
        await service.SaveEmail(mail);
        var stored = await Resolve<ISettingManager>().GetSettingValueAsync(EmailSettingNames.Smtp.Password);
        stored.ShouldNotBe("test-only");
        SimpleStringCipher.Instance.Decrypt(stored).ShouldBe("test-only");
        mail.SmtpHost = "other.example.test";
        await Should.ThrowAsync<UserFriendlyException>(() => service.SaveEmail(mail));
        LoginAsDefaultTenantAdmin();
        var tenant = Resolve<ITenantSettingsAppService>();
        var defaults = (await tenant.GetLoginAndEmailSettings()).Email;
        defaults.SmtpHost.ShouldBeNullOrEmpty();
        defaults.SmtpUserName.ShouldBeNullOrEmpty();
        defaults.DefaultFromAddress.ShouldBeNullOrEmpty();
        defaults.SmtpPassword.ShouldBeNull();
        defaults.HasPassword.ShouldBeFalse();
        defaults.SmtpPort.ShouldBe(465);
        var own = new TenantEmailSettingsEditDto
        {
            DefaultFromAddress = "tenant@example.test", DefaultFromDisplayName = "Tenant",
            SmtpHost = "tenant.example.test", SmtpPort = 587, SmtpUserName = "tenant",
            SmtpEnableSsl = true, SmtpUseAuthentication = true
        };
        await Should.ThrowAsync<UserFriendlyException>(() => tenant.SaveEmail(own));
        own.SmtpPassword = "tenant-secret";
        await tenant.SaveEmail(own);
        var saved = await tenant.GetLoginAndEmailSettings();
        saved.Email.SmtpHost.ShouldBe("tenant.example.test");
        saved.Email.SmtpPassword.ShouldBeNull();
        saved.Email.HasPassword.ShouldBeTrue();
        var smtp = Resolve<Abp.Net.Mail.Smtp.ISmtpEmailSenderConfiguration>();
        smtp.Host.ShouldBe("tenant.example.test");
        smtp.Password.ShouldBe("tenant-secret");
        await Should.ThrowAsync<AbpAuthorizationException>(() => service.GetLoginAndEmailSettings());
        LoginAsHostAdmin();
        mail.SmtpHost = "updated.example.test";
        mail.SmtpPassword = "updated-secret";
        await service.SaveEmail(mail);
        LoginAsDefaultTenantAdmin();
        smtp.Host.ShouldBe("tenant.example.test");
        smtp.Password.ShouldBe("tenant-secret");
    }

    [Fact]
    public async Task Anonymous_users_cannot_read_settings()
    {
        AbpSession.UserId = null;
        await Should.ThrowAsync<AbpAuthorizationException>(() => Resolve<IHostSettingsAppService>().GetLoginAndEmailSettings());
        await Should.ThrowAsync<AbpAuthorizationException>(() => Resolve<ITenantSettingsAppService>().GetLoginAndEmailSettings());
    }
}
