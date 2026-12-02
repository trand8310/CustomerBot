using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Application.Services;
using CustomerBot.Catalog.Dto;
using CustomerBot.Suppliers.Dto;

namespace CustomerBot.Suppliers;

public interface ISupplierAppService : IAsyncCrudAppService<SupplierDto, int, CatalogListInput, CreateSupplierDto, SupplierDto>
{
    Task<SupplierDto> RenewActivation(EntityDto<int> input);
}
