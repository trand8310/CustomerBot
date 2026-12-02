using System.Collections.Generic;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using CustomerBot.Suppliers.Dto;

namespace CustomerBot.Suppliers;

public interface ISupplierMemberAppService : IApplicationService
{
    Task<SupplierAccessDto> GetMyAccess();
    Task<List<SupplierMemberDto>> GetMembers();
    Task<SupplierMemberDto> Create(CreateSupplierMemberInput input);
    Task<SupplierMemberDto> Update(UpdateSupplierMemberInput input);
    Task<SupplierMemberDto> RenewActivation(EntityDto input);
}
