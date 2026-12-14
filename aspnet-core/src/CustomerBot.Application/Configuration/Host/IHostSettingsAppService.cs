using System.Threading.Tasks;
using Abp.Application.Services;
using CustomerBot.Configuration.Host.Dto;
using CustomerBot.Configuration.Dto;

namespace CustomerBot.Configuration.Host;

public interface IHostSettingsAppService : IApplicationService
{
    Task<HostSettingsEditDto> GetAllSettings();

    Task<LoginAndEmailSettingsDto> GetLoginAndEmailSettings();

    Task ChangeLoginCaptcha(CaptchaModeInput input);

    Task SaveEmail(EmailSettingsEditDto input);

    Task UpdateAllSettings(HostSettingsEditDto input);

    Task SendTestEmail(SendTestEmailInput input);
}

