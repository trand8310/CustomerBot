using System.Threading.Tasks;
using Abp.Application.Services;
using CustomerBot.Configuration.Tenants.Dto;
using CustomerBot.Configuration.Dto;
using CustomerBot.Configuration.Host.Dto;

namespace CustomerBot.Configuration.Tenants;

public interface ITenantSettingsAppService : IApplicationService
{
    Task<TenantSettingsEditDto> GetAllSettings();

    Task<LoginAndEmailSettingsDto> GetLoginAndEmailSettings();

    Task ChangeLoginCaptcha(CaptchaModeInput input);

    Task SaveEmail(TenantEmailSettingsEditDto input);

    Task SendTestEmail(SendTestEmailInput input);

    Task UpdateAllSettings(TenantSettingsEditDto input);

    Task ClearDarkLogo();

    Task ClearDarkLogoMinimal();

    Task ClearLightLogo();

    Task ClearLightLogoMinimal();

    Task ClearCustomCss();
}

