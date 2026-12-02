using System.ComponentModel.DataAnnotations;
using Abp.Auditing;
using Abp.Authorization.Users;
using CustomerBot.Authorization.Accounts;

namespace CustomerBot.Suppliers.Dto;

public class CreateSupplierMemberInput
{
    [Required, StringLength(64)]
    public string Name { get; set; }

    [Required, StringLength(AbpUserBase.MaxUserNameLength)]
    public string UserName { get; set; }

    [Required, EmailAddress, StringLength(AbpUserBase.MaxEmailAddressLength)]
    public string EmailAddress { get; set; }

    public bool CanQuote { get; set; }

    [StringLength(32, MinimumLength = 8)]
    [RegularExpression(AccountAppService.PasswordRegex)]
    [DisableAuditing]
    public string InitialPassword { get; set; }
}
