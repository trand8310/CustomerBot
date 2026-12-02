using Abp.Application.Services.Dto;
using Abp.AutoMapper;

namespace CustomerBot.Suppliers.Dto;

[AutoMap(typeof(Supplier))]
public class SupplierDto : CreateSupplierDto, IEntityDto<int>
{
    public int Id { get; set; }

    public string AccountUserName { get; set; }

    public bool AccountLinked { get; set; }

    public bool ActivationPending { get; set; }

    public string ActivationToken { get; set; }

    public int? ActivationTenantId { get; set; }
}
