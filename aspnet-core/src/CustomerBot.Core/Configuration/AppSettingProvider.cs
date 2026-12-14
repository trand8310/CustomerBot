using Abp.Configuration;
using System.Collections.Generic;

namespace CustomerBot.Configuration;

public class AppSettingProvider : SettingProvider
{
    public override IEnumerable<SettingDefinition> GetSettingDefinitions(SettingDefinitionProviderContext context)
    {
        return new[]
        {
            new SettingDefinition(AppSettings.UserManagement.UseCaptchaOnLogin, "auto",
                scopes: SettingScopes.Application | SettingScopes.Tenant,
                isInherited: false,
                clientVisibilityProvider: new VisibleSettingClientVisibilityProvider()),
            new SettingDefinition(AppSettingNames.UiTheme, "red", scopes: SettingScopes.Application | SettingScopes.Tenant | SettingScopes.User, clientVisibilityProvider: new VisibleSettingClientVisibilityProvider()),

            // UserManager reads these settings when changing a password. History is opt-in.
            new SettingDefinition(
                AppSettings.UserManagement.Password.EnableCheckingLastXPasswordWhenPasswordChange,
                "false",
                scopes: SettingScopes.Application | SettingScopes.Tenant),
            new SettingDefinition(
                AppSettings.UserManagement.Password.CheckingLastXPasswordCount,
                "0",
                scopes: SettingScopes.Application | SettingScopes.Tenant),

            // Gravatar profile picture settings.
            new SettingDefinition(
                AppSettings.UserManagement.AllowUsingGravatarProfilePicture,
                "false",
                scopes: SettingScopes.Application | SettingScopes.Tenant),
            new SettingDefinition(
                AppSettings.UserManagement.UseGravatarProfilePicture,
                "false",
                scopes: SettingScopes.User)
        };
    }
}
