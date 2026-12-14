using System.Threading.Tasks;
using Abp.Configuration;
using CustomerBot.Configuration;

namespace CustomerBot.Authorization.Users.Profile;

public static class GravatarSettings
{
    // A chat contact can belong to another tenant. Check the avatar owner's policy.
    public static Task<bool> IsGravatarAllowedAsync(this ISettingManager settings, int? tenantId)
    {
        const string key = AppSettings.UserManagement.AllowUsingGravatarProfilePicture;
        return tenantId.HasValue
            ? settings.GetSettingValueForTenantAsync<bool>(key, tenantId.Value)
            : settings.GetSettingValueForApplicationAsync<bool>(key);
    }
}
