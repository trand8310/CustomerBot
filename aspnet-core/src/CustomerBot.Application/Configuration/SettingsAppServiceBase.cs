using System;
using System.Threading.Tasks;
using Abp.Net.Mail;
using Abp.UI;
using Microsoft.Extensions.Configuration;
using CustomerBot.Configuration.Dto;
using CustomerBot.Configuration.Host.Dto;

namespace CustomerBot.Configuration;

public abstract class SettingsAppServiceBase : CustomerBotAppServiceBase
{
    private readonly IEmailSender _emailSender;
    private readonly IAppConfigurationAccessor _configurationAccessor;

    protected SettingsAppServiceBase(
        IEmailSender emailSender,
        IAppConfigurationAccessor configurationAccessor)
    {
        _emailSender = emailSender;
        _configurationAccessor = configurationAccessor;
    }

    #region Send Test Email

    public async Task SendTestEmail(SendTestEmailInput input)
    {
        try
        {
            await _emailSender.SendAsync(
                input.EmailAddress,
                L("TestEmail_Subject"),
                L("TestEmail_Body")
            );
        }
        catch (Exception e)
        {
            throw new UserFriendlyException("An error was encountered while sending an email. " + e.Message, e);
        }
    }

    private bool IsSocialLoginEnabled(string name)
    {
        return _configurationAccessor.Configuration.GetSection("Authentication:" + name).Exists() &&
               bool.Parse(_configurationAccessor.Configuration["Authentication:" + name + ":IsEnabled"]);
    }

    #endregion
}
