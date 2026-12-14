using Abp.AutoMapper;
using Abp.Configuration.Startup;
using Abp.Dependency;
using Abp.Localization;
using Abp.MailKit;
using Abp.Modules;
using Abp.Net.Mail;
using Abp.Net.Mail.Smtp;
using Abp.Reflection.Extensions;
using Abp.Runtime.Security;
using Abp.Timing;
using Abp.Zero;
using Abp.Zero.Configuration;
using Castle.MicroKernel.Registration;
using CustomerBot.Authorization.PasswordlessLogin;
using CustomerBot.Authorization.Roles;
using CustomerBot.Authorization.Users;
using CustomerBot.Chat;
using CustomerBot.Configuration;
using CustomerBot.Debugging;
using CustomerBot.Features;
using CustomerBot.Friendships;
using CustomerBot.Friendships.Cache;
using CustomerBot.Localization;
using CustomerBot.MultiTenancy;
using CustomerBot.Net.Emailing;
using CustomerBot.Notifications;
using CustomerBot.Timing;
using MailKit.Security;

namespace CustomerBot;

[DependsOn(
    typeof(AbpZeroCoreModule),
    typeof(AbpAutoMapperModule),
    typeof(AbpMailKitModule)
)]
public class CustomerBotCoreModule : AbpModule
{
    public override void PreInitialize()
    {
        Configuration.Auditing.IsEnabledForAnonymousUsers = true;

        // Declare entity types
        Configuration.Modules.Zero().EntityTypes.Tenant = typeof(Tenant);
        Configuration.Modules.Zero().EntityTypes.Role = typeof(Role);
        Configuration.Modules.Zero().EntityTypes.User = typeof(User);

        CustomerBotLocalizationConfigurer.Configure(Configuration.Localization);


        //Adding feature providers
        Configuration.Features.Providers.Add<AppFeatureProvider>();

        //Adding setting providers
        Configuration.Settings.Providers.Add<AppSettingProvider>();

        //Adding notification providers
        Configuration.Notifications.Providers.Add<AppNotificationProvider>();



        // Enable this line to create a multi-tenant application.
        Configuration.MultiTenancy.IsEnabled = CustomerBotConsts.MultiTenancyEnabled;

        // Configure roles
        AppRoleConfig.Configure(Configuration.Modules.Zero().RoleManagement);

        Configuration.Settings.Providers.Add<AppSettingProvider>();

        Configuration.Localization.Languages.Add(new LanguageInfo("zh-Hans", "简体中文", "famfamfam-flags cn"));





        // MailKit configuration
        Configuration.Modules.AbpMailKit().SecureSocketOption = SecureSocketOptions.Auto;
        Configuration.ReplaceService<IMailKitSmtpBuilder, CustomerBotMailKitSmtpBuilder>(DependencyLifeStyle.Transient);

        //Configure roles
        AppRoleConfig.Configure(Configuration.Modules.Zero().RoleManagement);

        if (DebugHelper.IsDebug)
        {
            //Disabling email sending in debug mode
            Configuration.ReplaceService<IEmailSender, NullEmailSender>(DependencyLifeStyle.Transient);
        }

        Configuration.ReplaceService(typeof(IEmailSenderConfiguration), () =>
        {
            Configuration.IocManager.IocContainer.Register(
                Component.For<IEmailSenderConfiguration, ISmtpEmailSenderConfiguration>()
                         .ImplementedBy<CustomerBotSmtpEmailSenderConfiguration>()
                         .LifestyleTransient()
            );
        });

        // Configures caching with sliding expiration times for  cache items.
        ConfigureCaching();

        //IocManager.Register<DashboardConfiguration>();

        Configuration.Notifications.Notifiers.Add<SmsRealTimeNotifier>();
        Configuration.Notifications.Notifiers.Add<EmailRealTimeNotifier>();



        Configuration.Settings.SettingEncryptionConfiguration.DefaultPassPhrase = CustomerBotConsts.DefaultPassPhrase;
        SimpleStringCipher.DefaultPassPhrase = CustomerBotConsts.DefaultPassPhrase;
    }

    public override void Initialize()
    {
        IocManager.RegisterAssemblyByConvention(typeof(CustomerBotCoreModule).GetAssembly());
    }

    public override void PostInitialize()
    {
        // Both the settings editor and the mail sender must use the same tenant-local defaults.
        var definitions = IocManager.Resolve<Abp.Configuration.ISettingDefinitionManager>();
        void MailDefault(string name, string value)
        {
            var definition = definitions.GetSettingDefinition(name);
            definition.IsInherited = false;
            definition.DefaultValue = value;
        }
        MailDefault(EmailSettingNames.DefaultFromAddress, "");
        MailDefault(EmailSettingNames.DefaultFromDisplayName, "");
        MailDefault(EmailSettingNames.Smtp.Host, "");
        MailDefault(EmailSettingNames.Smtp.Port, "465");
        MailDefault(EmailSettingNames.Smtp.UserName, "");
        MailDefault(EmailSettingNames.Smtp.Password, "");
        MailDefault(EmailSettingNames.Smtp.Domain, "");
        MailDefault(EmailSettingNames.Smtp.EnableSsl, "true");
        MailDefault(EmailSettingNames.Smtp.UseDefaultCredentials, "false");

        IocManager.RegisterIfNot<IChatCommunicator, NullChatCommunicator>();
        //IocManager.Register<IUserDelegationConfiguration, UserDelegationConfiguration>();

        IocManager.Resolve<ChatUserStateWatcher>().Initialize();
        IocManager.Resolve<AppTimes>().StartupTime = Clock.Now;
    }

    private void ConfigureCaching()
    {
        Configuration.Caching.Configure(FriendCacheItem.CacheName, cache =>
        {
            cache.DefaultSlidingExpireTime = FriendCacheItem.DefaultSlidingExpireTime;
        });

        Configuration.Caching.Configure(PasswordlessLoginCodeCacheItem.CacheName, cache =>
        {
            cache.DefaultSlidingExpireTime = PasswordlessLoginCodeCacheItem.DefaultSlidingExpireTime;
        });

 
 
    }
}
