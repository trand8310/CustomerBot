using Abp.Auditing;
using Abp.Authorization;
using Abp.Configuration;
using Abp.Localization;
using Abp.Runtime.Session;
using CustomerBot.Authorization.Users.Profile;
using CustomerBot.Configuration;
using CustomerBot.Sessions.Dto;
using CustomerBot.Users.Dto;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CustomerBot.Sessions;

public class SessionAppService : CustomerBotAppServiceBase, ISessionAppService
{
    [DisableAuditing]
    public async Task<GetCurrentLoginInformationsOutput> GetCurrentLoginInformations()
    {
        var output = new GetCurrentLoginInformationsOutput
        {
            Application = new ApplicationInfoDto
            {
                Version = AppVersionHelper.Version,
                ReleaseDate = AppVersionHelper.ReleaseDate,
                Features = new Dictionary<string, bool>()
            }
        };

        if (AbpSession.TenantId.HasValue)
        {
            output.Tenant = ObjectMapper.Map<TenantLoginInfoDto>(await GetCurrentTenantAsync());
        }

        if (AbpSession.UserId.HasValue)
        {
            var user = await GetCurrentUserAsync();
            output.User = ObjectMapper.Map<UserLoginInfoDto>(user);
            output.User.Name = user.GetDisplayName();
            output.User.AllowGravatar = await SettingManager.IsGravatarAllowedAsync(user.TenantId);
            // Keep the stored choice visible so a user can opt out even after a policy change.
            output.User.UseGravatar = await SettingManager.GetSettingValueAsync<bool>(
                AppSettings.UserManagement.UseGravatarProfilePicture);
        }

        return output;
    }

    [AbpAuthorize]
    public async Task ChangeLanguage(ChangeUserLanguageDto input)
    {
        await SettingManager.ChangeSettingForUserAsync(
            AbpSession.ToUserIdentifier(),
            LocalizationSettingNames.DefaultLanguage,
            input.LanguageName
        );
    }

    [AbpAuthorize]
    public async Task ChangeGravatarPreference(ChangeGravatarPreferenceInput input)
    {
        if (input.UseGravatar.Value && !await SettingManager.IsGravatarAllowedAsync(AbpSession.TenantId))
        {
            throw new AbpAuthorizationException("当前组织未允许使用 Gravatar 头像。");
        }

        await SettingManager.ChangeSettingForUserAsync(
            AbpSession.ToUserIdentifier(),
            AppSettings.UserManagement.UseGravatarProfilePicture,
            input.UseGravatar.Value ? "true" : "false");
    }
}
