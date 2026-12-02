using System.ComponentModel.DataAnnotations;
using Abp.Authorization.Users;

namespace CustomerBot.Suppliers.Dto;

public class SupplierAccountInput
{
    [Required]
    [StringLength(AbpUserBase.MaxUserNameLength)]
    public string UserName { get; set; }

    public bool UseExisting { get; set; }

    [EmailAddress]
    [StringLength(AbpUserBase.MaxEmailAddressLength)]
    public string EmailAddress { get; set; }
}
