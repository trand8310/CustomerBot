using System.Threading.Tasks;
using Abp.Configuration;

namespace CustomerBot.Configuration;

public static class LoginCaptchaMode
{
    public const string Key = AppSettings.UserManagement.UseCaptchaOnLogin;

    // Also handle values saved by the original boolean setting.
    public static async Task<string> GetAsync(ISettingManager manager) =>
        (await manager.GetSettingValueAsync(Key))?.ToLowerInvariant() switch
        {
            "true" or "enabled" => "enabled",
            "false" or "disabled" => "disabled",
            _ => "auto"
        };
}
