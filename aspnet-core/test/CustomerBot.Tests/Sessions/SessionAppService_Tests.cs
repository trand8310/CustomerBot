using Abp.Authorization;
using Abp.Configuration;
using Abp.Runtime.Session;
using CustomerBot.Authorization.Users.Profile;
using CustomerBot.Configuration;
using CustomerBot.Sessions;
using CustomerBot.Sessions.Dto;
using Shouldly;
using System.Threading.Tasks;
using Xunit;

namespace CustomerBot.Tests.Sessions;

public class SessionAppService_Tests : CustomerBotTestBase
{
    private readonly ISessionAppService _sessionAppService;

    public SessionAppService_Tests()
    {
        _sessionAppService = Resolve<ISessionAppService>();
    }

    [Fact]
    public async Task Gravatar_requires_both_tenant_permission_and_user_opt_in()
    {
        var settings = Resolve<ISettingManager>();
        var factory = Resolve<ProfileImageServiceFactory>();
        var owner = AbpSession.ToUserIdentifier();
        var enable = new ChangeGravatarPreferenceInput { UseGravatar = true };
        const string permission = AppSettings.UserManagement.AllowUsingGravatarProfilePicture;

        var initial = (await _sessionAppService.GetCurrentLoginInformations()).User;
        initial.AllowGravatar.ShouldBeFalse();
        initial.UseGravatar.ShouldBeFalse();
        await Should.ThrowAsync<AbpAuthorizationException>(() => _sessionAppService.ChangeGravatarPreference(enable));

        await settings.ChangeSettingForTenantAsync(AbpSession.GetTenantId(), permission, "true");
        var allowed = (await _sessionAppService.GetCurrentLoginInformations()).User;
        allowed.AllowGravatar.ShouldBeTrue();
        allowed.UseGravatar.ShouldBeFalse();
        using (var local = await factory.Get(owner))
        {
            local.Object.ShouldBeAssignableTo<LocalProfileImageService>();
        }

        await _sessionAppService.ChangeGravatarPreference(enable);
        (await _sessionAppService.GetCurrentLoginInformations()).User.UseGravatar.ShouldBeTrue();
        // Resolve the selection without requesting an image from the external service.
        using (var remote = await factory.Get(owner))
        {
            remote.Object.ShouldBeAssignableTo<GravatarProfileImageService>();
        }

        await settings.ChangeSettingForTenantAsync(AbpSession.GetTenantId(), permission, "false");
        using (var local = await factory.Get(owner))
        {
            local.Object.ShouldBeAssignableTo<LocalProfileImageService>();
        }

        var revoked = (await _sessionAppService.GetCurrentLoginInformations()).User;
        revoked.AllowGravatar.ShouldBeFalse();
        revoked.UseGravatar.ShouldBeTrue();
        await _sessionAppService.ChangeGravatarPreference(new ChangeGravatarPreferenceInput { UseGravatar = false });
        (await _sessionAppService.GetCurrentLoginInformations()).User.UseGravatar.ShouldBeFalse();
    }

    [MultiTenantFact]
    public async Task Should_Get_Current_User_When_Logged_In_As_Host()
    {
        // Arrange
        LoginAsHostAdmin();

        // Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        // Assert
        var currentUser = await GetCurrentUserAsync();
        output.User.ShouldNotBe(null);
        output.User.Name.ShouldBe(currentUser.GetDisplayName());

        output.Tenant.ShouldBe(null);
    }

    [Fact]
    public async Task Should_Get_Current_User_And_Tenant_When_Logged_In_As_Tenant()
    {
        // Act
        var output = await _sessionAppService.GetCurrentLoginInformations();

        // Assert
        var currentUser = await GetCurrentUserAsync();
        var currentTenant = await GetCurrentTenantAsync();

        output.User.ShouldNotBe(null);
        output.User.Name.ShouldBe(currentUser.GetDisplayName());

        output.Tenant.ShouldNotBe(null);
        output.Tenant.Name.ShouldBe(currentTenant.Name);
    }
}
