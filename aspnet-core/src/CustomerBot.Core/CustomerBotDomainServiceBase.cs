using Abp.Domain.Services;


namespace CustomerBot;

public abstract class CustomerBotDomainServiceBase : DomainService
{
    /* Add your common members for all your domain services. */

    protected CustomerBotDomainServiceBase()
    {
        LocalizationSourceName = CustomerBotConsts.LocalizationSourceName;
    }
}

