using Abp.Application.Services.Dto;

namespace CustomerBot.Suppliers.Dto;

public class SupplierMemberDto : EntityDto
{
    public string Name { get; set; }
    public string UserName { get; set; }
    public string EmailAddress { get; set; }
    public bool CanQuote { get; set; }
    public bool IsActive { get; set; }
    public bool ActivationPending { get; set; }
    public string ActivationToken { get; set; }
    public int? ActivationTenantId { get; set; }
}
