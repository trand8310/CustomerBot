using System.ComponentModel.DataAnnotations;
using Abp.Auditing;
using CustomerBot.Authorization.Accounts;

namespace CustomerBot.Suppliers.Dto;

public class ActivateSupplierAccountInput
{
    public int? TenantId { get; set; }

    [Required]
    [RegularExpression("^[A-F0-9]{64}$")]
    [DisableAuditing]
    public string Token { get; set; }

    [Required]
    [StringLength(32, MinimumLength = 8)]
    [RegularExpression(AccountAppService.PasswordRegex)]
    [DisableAuditing]
    public string Password { get; set; }
}
