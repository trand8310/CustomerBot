using Abp;

namespace CustomerBot.AbpZeroTemplate;

/// <summary>
/// This class can be used as a base class for services in this application.
/// It has some useful objects property-injected and has some basic methods most of services may need to.
/// It's suitable for non domain nor application service classes.
/// For domain services inherit <see cref="CustomerBotDomainServiceBase"/>.
/// For application services inherit CustomerBotAppServiceBase.
/// </summary>
public abstract class CustomerBotServiceBase : AbpServiceBase
{
    protected CustomerBotServiceBase()
    {
        LocalizationSourceName = CustomerBotConsts.LocalizationSourceName;
    }
}

