using System.Threading.Tasks;
using Abp.Application.Services;
using CustomerBot.Suppliers.Dto;

namespace CustomerBot.Suppliers;

public interface ISupplierAccountActivationAppService : IApplicationService
{
    Task Activate(ActivateSupplierAccountInput input);
}
