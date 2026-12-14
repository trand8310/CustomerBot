using Abp.AspNetCore;
using Abp.AspNetCore.Configuration;
using Abp.AspNetCore.SignalR;
using Abp.Configuration.Startup;
using Abp.HtmlSanitizer;
using Abp.HtmlSanitizer.Configuration;
using Abp.Modules;
using Abp.Reflection.Extensions;
using Abp.Runtime.Caching.Redis;
using Abp.Dependency;
using CustomerBot.Authentication.Captcha;
using Abp.Threading.BackgroundWorkers;
using Abp.Zero.Configuration;
using CustomerBot.Authentication.JwtBearer;
using CustomerBot.Authorization.Accounts;
using CustomerBot.Configuration;
using CustomerBot.Chat;
using CustomerBot.Web.Chat;
using CustomerBot.EntityFrameworkCore;
using CustomerBot.Procurement;
using CustomerBot.Web.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Text;

namespace CustomerBot
{
    [DependsOn(
         typeof(AbpRedisCacheModule),
         typeof(CustomerBotApplicationModule),
         typeof(CustomerBotEntityFrameworkModule),
         typeof(AbpAspNetCoreModule)
        , typeof(AbpAspNetCoreSignalRModule)
        , typeof(AbpHtmlSanitizerModule)
     )]
    public class CustomerBotWebCoreModule : AbpModule
    {
        private readonly IWebHostEnvironment _env;
        private readonly IConfigurationRoot _appConfiguration;

        public CustomerBotWebCoreModule(IWebHostEnvironment env)
        {
            _env = env;
            _appConfiguration = env.GetAppConfiguration();
        }

        public override void PreInitialize()
        {
            if (_appConfiguration.GetValue<bool>("Redis:Enabled"))
            {
                var connection = _appConfiguration["Redis:ConnectionString"];
                if (string.IsNullOrWhiteSpace(connection))
                    throw new InvalidOperationException("Redis:ConnectionString is required when Redis is enabled.");
                Configuration.Caching.UseRedis(options =>
                {
                    options.ConnectionString = connection;
                    options.DatabaseId = _appConfiguration.GetValue<int>("Redis:DatabaseId");
                });
                IocManager.Register<ILoginCaptchaStore, RedisLoginCaptchaStore>(DependencyLifeStyle.Singleton);
            }
            else
            {
                IocManager.Register<ILoginCaptchaStore, MemoryLoginCaptchaStore>(DependencyLifeStyle.Singleton);
            }

            Configuration.DefaultNameOrConnectionString = _appConfiguration.GetConnectionString(
                CustomerBotConsts.ConnectionStringName
            );

            // Use database for language management
            Configuration.Modules.Zero().LanguageManagement.EnableDbLocalization();

            Configuration.Modules.AbpAspNetCore()
                 .CreateControllersForAppServices(
                     typeof(CustomerBotApplicationModule).GetAssembly()
                 );

            ConfigureTokenAuth();

            Configuration.ReplaceService<IAppConfigurationAccessor, AppConfigurationAccessor>();

            Configuration.ReplaceService<IAppConfigurationWriter, AppConfigurationWriter>();

            Configuration.Modules.AbpHtmlSanitizer()
            .KeepChildNodes()
            .AddSelector<IAccountAppService>(x => nameof(x.IsTenantAvailable))
            .AddSelector<IAccountAppService>(x => nameof(x.Register));
        }

        private void ConfigureTokenAuth()
        {
            IocManager.Register<TokenAuthConfiguration>();
            var tokenAuthConfig = IocManager.Resolve<TokenAuthConfiguration>();

            tokenAuthConfig.SecurityKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(_appConfiguration["Authentication:JwtBearer:SecurityKey"]));
            tokenAuthConfig.Issuer = _appConfiguration["Authentication:JwtBearer:Issuer"];
            tokenAuthConfig.Audience = _appConfiguration["Authentication:JwtBearer:Audience"];
            tokenAuthConfig.SigningCredentials = new SigningCredentials(tokenAuthConfig.SecurityKey, SecurityAlgorithms.HmacSha256);
            tokenAuthConfig.Expiration = TimeSpan.FromDays(1);
        }

        public override void Initialize()
        {
            IocManager.Register<IChatAttachmentStorage, FileSystemChatAttachmentStorage>(
                Abp.Dependency.DependencyLifeStyle.Singleton);

            IocManager.RegisterAssemblyByConvention(typeof(CustomerBotWebCoreModule).GetAssembly());
        }

        public override void PostInitialize()
        {
            IocManager.Resolve<IBackgroundWorkerManager>().Add(IocManager.Resolve<InquiryDeadlineReminderWorker>());
            IocManager.Resolve<ApplicationPartManager>()
                .AddApplicationPartsIfNotAddedBefore(typeof(CustomerBotWebCoreModule).Assembly);
        }
    }
}
