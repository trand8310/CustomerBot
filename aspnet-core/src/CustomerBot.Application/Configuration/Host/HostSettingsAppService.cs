using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Abp.Authorization;
using Abp.Collections.Extensions;
using Abp.Configuration;
using Abp.Configuration.Startup;
using Abp.Extensions;
using Abp.Json;
using Abp.Net.Mail;
using Abp.Runtime.Session;
using Abp.Timing;
using Abp.UI;
using Abp.Zero.Configuration;
using CustomerBot.Authentication;
using CustomerBot.Authorization;
using CustomerBot.Configuration.Dto;
using CustomerBot.Configuration.Host.Dto;
using CustomerBot.Editions;
using CustomerBot.Security;
using CustomerBot.Timing;
using CustomerBot.Timing.Dto;

namespace CustomerBot.Configuration.Host;

[AbpAuthorize(AppPermissions.Pages_Administration_Host_Settings)]
public class HostSettingsAppService : SettingsAppServiceBase, IHostSettingsAppService
{

    private readonly EditionManager _editionManager;
    private readonly ITimeZoneService _timeZoneService;
    readonly ISettingDefinitionManager _settingDefinitionManager;

    public HostSettingsAppService(
        IEmailSender emailSender,
        EditionManager editionManager,
        ITimeZoneService timeZoneService,
        ISettingDefinitionManager settingDefinitionManager,
        IAppConfigurationAccessor configurationAccessor) : base(emailSender, configurationAccessor)
    {
        _editionManager = editionManager;
        _timeZoneService = timeZoneService;
        _settingDefinitionManager = settingDefinitionManager;
    }

    #region Get Settings

    public async Task<LoginAndEmailSettingsDto> GetLoginAndEmailSettings() => new()
    {
        LoginCaptchaMode = await LoginCaptchaMode.GetAsync(SettingManager),
        Email = await GetEmailSettingsAsync()
    };

    public Task ChangeLoginCaptcha(CaptchaModeInput input) =>
        SettingManager.ChangeSettingForApplicationAsync(LoginCaptchaMode.Key, input.Mode);

    [Abp.Auditing.DisableAuditing]
    public Task SaveEmail(EmailSettingsEditDto input) => UpdateEmailSettingsAsync(input);

    public Task SendTestEmail(SendTestEmailInput input) => SendTestEmailAsync(input);

    public async Task<HostSettingsEditDto> GetAllSettings()
    {
        return new HostSettingsEditDto
        {
            General = await GetGeneralSettingsAsync(),
            TenantManagement = await GetTenantManagementSettingsAsync(),
            UserManagement = await GetUserManagementAsync(),
            Email = await GetEmailSettingsAsync(),
            Security = await GetSecuritySettingsAsync(),
            OtherSettings = await GetOtherSettingsAsync(),
        };
    }

    private async Task<GeneralSettingsEditDto> GetGeneralSettingsAsync()
    {
        var timezone = await SettingManager.GetSettingValueForApplicationAsync(TimingSettingNames.TimeZone);
        var settings = new GeneralSettingsEditDto
        {
            Timezone = timezone,
            TimezoneForComparison = timezone
        };

        var defaultTimeZoneId =
            await _timeZoneService.GetDefaultTimezoneAsync(SettingScopes.Application, AbpSession.TenantId);
        if (settings.Timezone == defaultTimeZoneId)
        {
            settings.Timezone = string.Empty;
        }

        return settings;
    }

    private async Task<TenantManagementSettingsEditDto> GetTenantManagementSettingsAsync()
    {
        var settings = new TenantManagementSettingsEditDto
        {
            AllowSelfRegistration =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement.AllowSelfRegistration),
            IsNewRegisteredTenantActiveByDefault =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement
                    .IsNewRegisteredTenantActiveByDefault),

            CaptchaSettings = new CaptchaSettingsEditDto()
            {
                UseCaptchaOnRegistration =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement
                    .UseCaptchaOnRegistration),
                UseCaptchaOnEmailActivation =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement
                    .UseCaptchaOnEmailActivation),
                UseCaptchaOnResetPassword =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement
                    .UseCaptchaOnResetPassword),
            },

            IsRestrictedEmailDomainEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.TenantManagement.IsRestrictedEmailDomainEnabled),
        };

        var defaultEditionId =
            await SettingManager.GetSettingValueAsync(AppSettings.TenantManagement.DefaultEdition);
        if (!string.IsNullOrEmpty(defaultEditionId) &&
            (await _editionManager.FindByIdAsync(Convert.ToInt32(defaultEditionId)) != null))
        {
            settings.DefaultEditionId = Convert.ToInt32(defaultEditionId);
        }

        return settings;
    }

    private async Task<HostUserManagementSettingsEditDto> GetUserManagementAsync()
    {
        return new HostUserManagementSettingsEditDto
        {
            IsEmailConfirmationRequiredForLogin =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                    .IsEmailConfirmationRequiredForLogin),
            SmsVerificationEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.SmsVerificationEnabled),
            IsCookieConsentEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.IsCookieConsentEnabled),
            IsQuickThemeSelectEnabled =
                await SettingManager.GetSettingValueAsync<bool>(
                    AppSettings.UserManagement.IsQuickThemeSelectEnabled),
            UseCaptchaOnLogin = await LoginCaptchaMode.GetAsync(SettingManager) == "enabled",
            AllowUsingGravatarProfilePicture =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement
                    .AllowUsingGravatarProfilePicture),
            MaxProfilePictureSizeInMB =
                await SettingManager.GetSettingValueAsync<float>(AppSettings.UserManagement.MaxProfilePictureSizeInMB),
            MaxProfilePictureWidth =
                await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.MaxProfilePictureWidth),
            MaxProfilePictureHeight =
                await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.MaxProfilePictureHeight),

            SessionTimeOutSettings = new SessionTimeOutSettingsEditDto
            {
                IsEnabled = await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement
                    .SessionTimeOut.IsEnabled),
                TimeOutSecond =
                    await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.SessionTimeOut
                        .TimeOutSecond),
                ShowTimeOutNotificationSecond =
                    await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.SessionTimeOut
                        .ShowTimeOutNotificationSecond),
                ShowLockScreenWhenTimedOut =
                    await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.SessionTimeOut
                        .ShowLockScreenWhenTimedOut)
            },

            PasswordlessLogin = await GetPasswordlessLoginSettingsAsync(),

            IsQrLoginEnabled = await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.IsQrLoginEnabled)
        };
    }

    private async Task<EmailSettingsEditDto> GetEmailSettingsAsync()
    {
        var smtpPassword = await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.Password);

        // If user uses default credentials, use authentication should be false.
        var useAuthentication =
            !await SettingManager.GetSettingValueAsync<bool>(EmailSettingNames.Smtp.UseDefaultCredentials);

        return new EmailSettingsEditDto
        {
            DefaultFromAddress = await SettingManager.GetSettingValueAsync(EmailSettingNames.DefaultFromAddress),
            DefaultFromDisplayName =
                await SettingManager.GetSettingValueAsync(EmailSettingNames.DefaultFromDisplayName),
            SmtpHost = await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.Host),
            SmtpPort = await SettingManager.GetSettingValueAsync<int>(EmailSettingNames.Smtp.Port),
            SmtpUserName = await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.UserName),
            HasPassword = !string.IsNullOrEmpty(smtpPassword),
            SmtpDomain = await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.Domain),
            SmtpEnableSsl = await SettingManager.GetSettingValueAsync<bool>(EmailSettingNames.Smtp.EnableSsl),
            SmtpUseAuthentication = useAuthentication
        };
    }

    private async Task<SecuritySettingsEditDto> GetSecuritySettingsAsync()
    {
        var passwordComplexitySetting = new PasswordComplexitySetting
        {
            RequireDigit =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                    .PasswordComplexity.RequireDigit),
            RequireLowercase =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                    .PasswordComplexity.RequireLowercase),
            RequireNonAlphanumeric =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                    .PasswordComplexity.RequireNonAlphanumeric),
            RequireUppercase =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                    .PasswordComplexity.RequireUppercase),
            RequiredLength =
                await SettingManager.GetSettingValueAsync<int>(AbpZeroSettingNames.UserManagement.PasswordComplexity
                    .RequiredLength)
        };

        var defaultPasswordComplexitySetting = new PasswordComplexitySetting
        {
            RequireDigit = Convert.ToBoolean(_settingDefinitionManager
                .GetSettingDefinition(AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireDigit)
                .DefaultValue),
            RequireLowercase = Convert.ToBoolean(_settingDefinitionManager
                .GetSettingDefinition(AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireLowercase)
                .DefaultValue),
            RequireNonAlphanumeric = Convert.ToBoolean(_settingDefinitionManager
                .GetSettingDefinition(AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireNonAlphanumeric)
                .DefaultValue),
            RequireUppercase = Convert.ToBoolean(_settingDefinitionManager
                .GetSettingDefinition(AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireUppercase)
                .DefaultValue),
            RequiredLength = Convert.ToInt32(_settingDefinitionManager
                .GetSettingDefinition(AbpZeroSettingNames.UserManagement.PasswordComplexity.RequiredLength)
                .DefaultValue)
        };

        return new SecuritySettingsEditDto
        {
            UseDefaultPasswordComplexitySettings =
                passwordComplexitySetting.Equals(defaultPasswordComplexitySetting),
            PasswordComplexity = passwordComplexitySetting,
            DefaultPasswordComplexity = defaultPasswordComplexitySetting,
            UserLockOut = await GetUserLockOutSettingsAsync(),
            TwoFactorLogin = await GetTwoFactorLoginSettingsAsync(),
            AllowOneConcurrentLoginPerUser = await GetOneConcurrentLoginPerUserSetting(),
            UserPasswordSettings = await GetUserPasswordSettings()
        };
    }

    private async Task<HostBillingSettingsEditDto> GetBillingSettingsAsync()
    {
        return new HostBillingSettingsEditDto
        {
            LegalName = await SettingManager.GetSettingValueAsync(AppSettings.HostManagement.BillingLegalName),
            Address = await SettingManager.GetSettingValueAsync(AppSettings.HostManagement.BillingAddress)
        };
    }

    private async Task<OtherSettingsEditDto> GetOtherSettingsAsync()
    {
        return new OtherSettingsEditDto()
        {
            IsQuickThemeSelectEnabled =
                await SettingManager.GetSettingValueAsync<bool>(
                    AppSettings.UserManagement.IsQuickThemeSelectEnabled)
        };
    }

    private async Task<UserLockOutSettingsEditDto> GetUserLockOutSettingsAsync()
    {
        return new UserLockOutSettingsEditDto
        {
            IsEnabled = await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                .UserLockOut.IsEnabled),
            MaxFailedAccessAttemptsBeforeLockout =
                await SettingManager.GetSettingValueAsync<int>(AbpZeroSettingNames.UserManagement.UserLockOut
                    .MaxFailedAccessAttemptsBeforeLockout),
            DefaultAccountLockoutSeconds =
                await SettingManager.GetSettingValueAsync<int>(AbpZeroSettingNames.UserManagement.UserLockOut
                    .DefaultAccountLockoutSeconds)
        };
    }

    private async Task<TwoFactorLoginSettingsEditDto> GetTwoFactorLoginSettingsAsync()
    {
        var twoFactorLoginSettingsEditDto = new TwoFactorLoginSettingsEditDto
        {
            IsEnabled = await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement
                .TwoFactorLogin.IsEnabled),
            IsEmailProviderEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement.TwoFactorLogin
                    .IsEmailProviderEnabled),
            IsSmsProviderEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement.TwoFactorLogin
                    .IsSmsProviderEnabled),
            IsRememberBrowserEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AbpZeroSettingNames.UserManagement.TwoFactorLogin
                    .IsRememberBrowserEnabled),
            IsGoogleAuthenticatorEnabled =
                await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.TwoFactorLogin
                    .IsGoogleAuthenticatorEnabled)
        };
        return twoFactorLoginSettingsEditDto;
    }

    private async Task<PasswordlessLoginSettingsEditDto> GetPasswordlessLoginSettingsAsync()
    {
        var settings = new PasswordlessLoginSettingsEditDto
        {
            IsEmailProviderEnabledForApplication = await SettingManager.GetSettingValueForApplicationAsync<bool>
            (AppSettings.UserManagement.PasswordlessLogin.IsEmailPasswordlessLoginEnabled),

            IsSmsProviderEnabledForApplication = await SettingManager.GetSettingValueForApplicationAsync<bool>
            (AppSettings.UserManagement.PasswordlessLogin.IsSmsPasswordlessLoginEnabled)
        };

        return settings;
    }

    private async Task<bool> GetOneConcurrentLoginPerUserSetting()
    {
        return await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement
            .AllowOneConcurrentLoginPerUser);
    }


    private async Task<UserPasswordSettingsEditDto> GetUserPasswordSettings()
    {
        return new UserPasswordSettingsEditDto
        {
            EnableCheckingLastXPasswordWhenPasswordChange = await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.Password.EnableCheckingLastXPasswordWhenPasswordChange),
            CheckingLastXPasswordCount = await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.Password.CheckingLastXPasswordCount),
            EnablePasswordExpiration = await SettingManager.GetSettingValueAsync<bool>(AppSettings.UserManagement.Password.EnablePasswordExpiration),
            PasswordExpirationDayCount = await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.Password.PasswordExpirationDayCount),
            PasswordResetCodeExpirationHours = await SettingManager.GetSettingValueAsync<int>(AppSettings.UserManagement.Password.PasswordResetCodeExpirationHours),
        };
    }
    #endregion

    #region Update Settings

    public async Task UpdateAllSettings(HostSettingsEditDto input)
    {
        await UpdateGeneralSettingsAsync(input.General);
        await UpdateTenantManagementAsync(input.TenantManagement);
        await UpdateUserManagementSettingsAsync(input.UserManagement);
        await UpdateSecuritySettingsAsync(input.Security);
        await UpdateEmailSettingsAsync(input.Email);
        await UpdateOtherSettingsAsync(input.OtherSettings);
    }

    private async Task UpdateOtherSettingsAsync(OtherSettingsEditDto input)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.IsQuickThemeSelectEnabled,
            input.IsQuickThemeSelectEnabled.ToString().ToLowerInvariant()
        );
    }

    private async Task UpdateBillingSettingsAsync(HostBillingSettingsEditDto input)
    {
        await SettingManager.ChangeSettingForApplicationAsync(AppSettings.HostManagement.BillingLegalName,
            input.LegalName);
        await SettingManager.ChangeSettingForApplicationAsync(AppSettings.HostManagement.BillingAddress,
            input.Address);
    }

    private async Task UpdateGeneralSettingsAsync(GeneralSettingsEditDto settings)
    {
        if (Clock.SupportsMultipleTimezone)
        {
            if (settings.Timezone.IsNullOrEmpty())
            {
                var defaultValue =
                   await _timeZoneService.GetDefaultTimezoneAsync(SettingScopes.Application, AbpSession.TenantId);
                await SettingManager.ChangeSettingForApplicationAsync(TimingSettingNames.TimeZone, defaultValue);
            }
            else
            {
                _timeZoneService.ValidateTimezone(settings.Timezone);
                await SettingManager.ChangeSettingForApplicationAsync(TimingSettingNames.TimeZone,
                    settings.Timezone);
            }
        }
    }

    private async Task UpdateTenantManagementAsync(TenantManagementSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.AllowSelfRegistration,
            settings.AllowSelfRegistration.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.IsNewRegisteredTenantActiveByDefault,
            settings.IsNewRegisteredTenantActiveByDefault.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.UseCaptchaOnRegistration,
            settings.CaptchaSettings.UseCaptchaOnRegistration.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.UseCaptchaOnEmailActivation,
            settings.CaptchaSettings.UseCaptchaOnEmailActivation.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.UseCaptchaOnResetPassword,
            settings.CaptchaSettings.UseCaptchaOnResetPassword.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.DefaultEdition,
            settings.DefaultEditionId?.ToString() ?? ""
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.TenantManagement.IsRestrictedEmailDomainEnabled,
            settings.IsRestrictedEmailDomainEnabled.ToString().ToLowerInvariant()
        );
    }

    private async Task UpdateUserManagementSettingsAsync(HostUserManagementSettingsEditDto settings)
    {
        await CheckUserConfirmationStatus(settings);

        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.IsEmailConfirmationRequiredForLogin,
            settings.IsEmailConfirmationRequiredForLogin.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.SmsVerificationEnabled,
            settings.SmsVerificationEnabled.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.IsCookieConsentEnabled,
            settings.IsCookieConsentEnabled.ToString().ToLowerInvariant()
        );

        if (settings.UseCaptchaOnLogin != (await LoginCaptchaMode.GetAsync(SettingManager) == "enabled"))
            await ChangeLoginCaptcha(new CaptchaModeInput { Mode = settings.UseCaptchaOnLogin ? "enabled" : "disabled" });

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.AllowUsingGravatarProfilePicture,
            settings.AllowUsingGravatarProfilePicture.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.IsQrLoginEnabled,
            settings.IsQrLoginEnabled.ToString().ToLowerInvariant()
        );

        await UpdateProfilePictureSettingsAsync(settings);
        await UpdateUserManagementSessionTimeOutSettingsAsync(settings.SessionTimeOutSettings);
        await UpdatePasswordlessLoginSettingsAsync(settings.PasswordlessLogin);
    }

    private async Task UpdateProfilePictureSettingsAsync(HostUserManagementSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.MaxProfilePictureSizeInMB,
            settings.MaxProfilePictureSizeInMB.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.MaxProfilePictureWidth,
            settings.MaxProfilePictureWidth.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.MaxProfilePictureHeight,
            settings.MaxProfilePictureHeight.ToString()
        );
    }

    private async Task CheckUserConfirmationStatus(HostUserManagementSettingsEditDto settings)
    {
        var user = await GetCurrentUserAsync();

        if (!user.IsEmailConfirmed && settings.IsEmailConfirmationRequiredForLogin)
        {
            throw new UserFriendlyException(L("CurrentUsersEmailIsNotConfirmed"));
        }

        if (!user.IsPhoneNumberConfirmed && settings.SmsVerificationEnabled)
        {
            throw new UserFriendlyException(L("CurrentUsersPhoneNumberIsNotConfirmed"));
        }
    }

    private async Task UpdatePasswordlessLoginSettingsAsync(PasswordlessLoginSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
          AppSettings.UserManagement.PasswordlessLogin.IsEmailPasswordlessLoginEnabled,
          settings.IsEmailProviderEnabledForApplication.ToString().ToLowerInvariant()
      );

        await SettingManager.ChangeSettingForApplicationAsync(
           AppSettings.UserManagement.PasswordlessLogin.IsSmsPasswordlessLoginEnabled,
           settings.IsSmsProviderEnabledForApplication.ToString().ToLowerInvariant()
       );
    }

    private async Task UpdateUserManagementPasswordSettingsAsync(UserPasswordSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.Password.EnableCheckingLastXPasswordWhenPasswordChange,
            settings.EnableCheckingLastXPasswordWhenPasswordChange.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.Password.CheckingLastXPasswordCount,
            settings.CheckingLastXPasswordCount.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.Password.EnablePasswordExpiration,
            settings.EnablePasswordExpiration.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.Password.PasswordExpirationDayCount,
            settings.PasswordExpirationDayCount.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.Password.PasswordResetCodeExpirationHours,
            settings.PasswordResetCodeExpirationHours.ToString()
        );
    }

    private async Task UpdateUserManagementSessionTimeOutSettingsAsync(SessionTimeOutSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.SessionTimeOut.IsEnabled,
            settings.IsEnabled.ToString().ToLowerInvariant()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.SessionTimeOut.TimeOutSecond,
            settings.TimeOutSecond.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.SessionTimeOut.ShowTimeOutNotificationSecond,
            settings.ShowTimeOutNotificationSecond.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.SessionTimeOut.ShowLockScreenWhenTimedOut,
            settings.ShowLockScreenWhenTimedOut.ToString()
        );
    }

    private async Task UpdateSecuritySettingsAsync(SecuritySettingsEditDto settings)
    {
        if (settings.UseDefaultPasswordComplexitySettings)
        {
            await UpdatePasswordComplexitySettingsAsync(settings.DefaultPasswordComplexity);
        }
        else
        {
            if (settings.PasswordComplexity.RequiredLength < settings.PasswordComplexity.AllowedMinimumLength)
            {
                throw new UserFriendlyException(L("AllowedMinimumLength", settings.PasswordComplexity.AllowedMinimumLength));
            }

            await UpdatePasswordComplexitySettingsAsync(settings.PasswordComplexity);
        }

        await UpdateUserLockOutSettingsAsync(settings.UserLockOut);
        await UpdateTwoFactorLoginSettingsAsync(settings.TwoFactorLogin);
        await UpdateOneConcurrentLoginPerUserSettingAsync(settings.AllowOneConcurrentLoginPerUser);
        await UpdateUserManagementPasswordSettingsAsync(settings.UserPasswordSettings);
    }

    private async Task UpdatePasswordComplexitySettingsAsync(PasswordComplexitySetting settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireDigit,
            settings.RequireDigit.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireLowercase,
            settings.RequireLowercase.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireNonAlphanumeric,
            settings.RequireNonAlphanumeric.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.PasswordComplexity.RequireUppercase,
            settings.RequireUppercase.ToString()
        );

        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.PasswordComplexity.RequiredLength,
            settings.RequiredLength.ToString()
        );
    }

    private async Task UpdateUserLockOutSettingsAsync(UserLockOutSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.UserLockOut.IsEnabled,
            settings.IsEnabled.ToString().ToLowerInvariant()
        );

        if (settings.DefaultAccountLockoutSeconds.HasValue)
        {
            await SettingManager.ChangeSettingForApplicationAsync(
                AbpZeroSettingNames.UserManagement.UserLockOut.DefaultAccountLockoutSeconds,
                settings.DefaultAccountLockoutSeconds.ToString()
            );
        }

        if (settings.MaxFailedAccessAttemptsBeforeLockout.HasValue)
        {
            await SettingManager.ChangeSettingForApplicationAsync(
                AbpZeroSettingNames.UserManagement.UserLockOut.MaxFailedAccessAttemptsBeforeLockout,
                settings.MaxFailedAccessAttemptsBeforeLockout.ToString()
            );
        }
    }

    private async Task UpdateTwoFactorLoginSettingsAsync(TwoFactorLoginSettingsEditDto settings)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.TwoFactorLogin.IsEnabled,
            settings.IsEnabled.ToString().ToLowerInvariant());
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.TwoFactorLogin.IsEmailProviderEnabled,
            settings.IsEmailProviderEnabled.ToString().ToLowerInvariant());
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.TwoFactorLogin.IsSmsProviderEnabled,
            settings.IsSmsProviderEnabled.ToString().ToLowerInvariant());
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.TwoFactorLogin.IsGoogleAuthenticatorEnabled,
            settings.IsGoogleAuthenticatorEnabled.ToString().ToLowerInvariant());
        await SettingManager.ChangeSettingForApplicationAsync(
            AbpZeroSettingNames.UserManagement.TwoFactorLogin.IsRememberBrowserEnabled,
            settings.IsRememberBrowserEnabled.ToString().ToLowerInvariant());
    }

    private async Task UpdateEmailSettingsAsync(EmailSettingsEditDto settings)
    {
        var password = GetNewSmtpPassword(settings, await GetEmailSettingsAsync());
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.DefaultFromAddress,
            settings.DefaultFromAddress);
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.DefaultFromDisplayName,
            settings.DefaultFromDisplayName);
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.Host, settings.SmtpHost);
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.Port,
            settings.SmtpPort.ToString(CultureInfo.InvariantCulture));
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.UserName,
            settings.SmtpUserName);
        if (password != null)
            await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.Password, password);
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.Domain, settings.SmtpDomain);
        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.EnableSsl,
            settings.SmtpEnableSsl.ToString().ToLowerInvariant());

        // If user uses authentication, use default credentials should be false.
        var useDefaultCredentials = (!settings.SmtpUseAuthentication).ToString().ToLowerInvariant();

        await SettingManager.ChangeSettingForApplicationAsync(EmailSettingNames.Smtp.UseDefaultCredentials,
            useDefaultCredentials);
    }

    private async Task UpdateOneConcurrentLoginPerUserSettingAsync(bool allowOneConcurrentLoginPerUser)
    {
        await SettingManager.ChangeSettingForApplicationAsync(
            AppSettings.UserManagement.AllowOneConcurrentLoginPerUser, allowOneConcurrentLoginPerUser.ToString());
    }



    #endregion
}
