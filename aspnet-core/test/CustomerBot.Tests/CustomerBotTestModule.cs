using Abp.AutoMapper;
using Abp.Configuration.Startup;
using Abp.Dependency;
using Abp.Modules;
using Abp.Net.Mail;
using Abp.TestBase;
using Abp.Zero.Configuration;
using Abp.Zero.EntityFrameworkCore;
using CustomerBot.EntityFrameworkCore;
using CustomerBot.Procurement;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using CustomerBot.Tests.DependencyInjection;
using Castle.MicroKernel.Registration;
using NSubstitute;
using System;

namespace CustomerBot.Tests;

[DependsOn(
    typeof(CustomerBotApplicationModule),
    typeof(CustomerBotEntityFrameworkModule),
    typeof(AbpTestBaseModule)
    )]
public class CustomerBotTestModule : AbpModule
{
    public CustomerBotTestModule(CustomerBotEntityFrameworkModule abpProjectNameEntityFrameworkModule)
    {
        abpProjectNameEntityFrameworkModule.SkipDbContextRegistration = true;
        abpProjectNameEntityFrameworkModule.SkipDbSeed = true;
    }

    public override void PreInitialize()
    {
        Configuration.UnitOfWork.Timeout = TimeSpan.FromMinutes(30);
        Configuration.UnitOfWork.IsTransactional = false;

        // Disable static mapper usage since it breaks unit tests (see https://github.com/aspnetboilerplate/aspnetboilerplate/issues/2052)
        Configuration.Modules.AbpAutoMapper().UseStaticMapper = false;

        Configuration.BackgroundJobs.IsJobExecutionEnabled = false;

        // Use database for language management
        Configuration.Modules.Zero().LanguageManagement.EnableDbLocalization();

        RegisterFakeService<AbpZeroDbMigrator<CustomerBotDbContext>>();
        RegisterFakeService<CustomerBot.Configuration.IAppConfigurationAccessor>();

        var counters = new ConcurrentDictionary<string, int>();
        var sequence = Substitute.For<IProcurementNumberSequence>();
        sequence.NextAsync(Arg.Any<string>()).Returns(call =>
            Task.FromResult(counters.AddOrUpdate(call.Arg<string>(), 1, (_, n) => n + 1)));
        Configuration.ReplaceService<IProcurementNumberSequence>(() =>
            IocManager.IocContainer.Register(Component.For<IProcurementNumberSequence>().Instance(sequence)));

        Configuration.ReplaceService<IEmailSender, NullEmailSender>(DependencyLifeStyle.Transient);
    }

    public override void Initialize()
    {
        ServiceCollectionRegistrar.Register(IocManager);
    }

    private void RegisterFakeService<TService>() where TService : class
    {
        IocManager.IocContainer.Register(
            Component.For<TService>()
                .UsingFactoryMethod(() => Substitute.For<TService>())
                .LifestyleSingleton()
        );
    }
}
