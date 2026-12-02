using Abp.Application.Services.Dto;

namespace CustomerBot.Suppliers.Dto;

public class UpdateSupplierMemberInput : EntityDto
{
    public bool CanQuote { get; set; }
    public bool IsActive { get; set; }
}
