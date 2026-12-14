using System;
using System.Threading.Tasks;
using Abp.Net.Mail;
using Abp.Authorization;
using Abp.Runtime.Security;
using CustomerBot.Debugging;
using System.Net.Mail;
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

    protected string GetNewSmtpPassword(EmailSettingsEditDto input, EmailSettingsEditDto current)
    {
        if (!MailAddress.TryCreate(input.DefaultFromAddress, out var from) || from.Address != input.DefaultFromAddress ||
            Uri.CheckHostName(input.SmtpHost) == UriHostNameType.Unknown || input.SmtpPort is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(input.DefaultFromDisplayName) ||
            input.DefaultFromDisplayName.IndexOfAny(['\r', '\n']) >= 0 ||
            (input.SmtpUseAuthentication && string.IsNullOrWhiteSpace(input.SmtpUserName)))
            throw new UserFriendlyException(L("InvalidMailSettings"));

        if (input.SmtpUseAuthentication && !string.IsNullOrEmpty(input.SmtpPassword))
            return SimpleStringCipher.Instance.Encrypt(input.SmtpPassword);

        // A blank password may only reuse an existing secret for the same transport and identity.
        var sameServer = string.Equals(current.SmtpHost, input.SmtpHost, StringComparison.OrdinalIgnoreCase) &&
                         current.SmtpPort == input.SmtpPort && current.SmtpEnableSsl == input.SmtpEnableSsl &&
                         current.SmtpUserName == input.SmtpUserName && (current.SmtpDomain ?? "") == (input.SmtpDomain ?? "");
        if (input.SmtpUseAuthentication && (!sameServer || !current.HasPassword))
            throw new UserFriendlyException(L("MailPasswordRequired"));
        return sameServer ? null : "";
    }

    #region Send Test Email

    protected async Task SendTestEmailAsync(SendTestEmailInput input)
    {
        if (DebugHelper.IsDebug) throw new AbpAuthorizationException();
        try
        {
            await _emailSender.SendAsync(
                input.EmailAddress,
                L("MailTestSubject"),
                L("MailTestBody"),
                false
            );
        }
        catch (Exception)
        {
            throw new UserFriendlyException(L("MailTestFailed"));
        }
    }

    private bool IsSocialLoginEnabled(string name)
    {
        return _configurationAccessor.Configuration.GetSection("Authentication:" + name).Exists() &&
               bool.Parse(_configurationAccessor.Configuration["Authentication:" + name + ":IsEnabled"]);
    }

    #endregion
}
