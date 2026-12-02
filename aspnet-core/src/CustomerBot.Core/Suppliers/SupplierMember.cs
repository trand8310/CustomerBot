using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using CustomerBot.Authorization.Users;

namespace CustomerBot.Suppliers;

[Table("AppSupplierMembers")]
public class SupplierMember : FullAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; }
    public long UserId { get; set; }
    public User User { get; set; }

    public bool CanQuote { get; set; }

    [StringLength(64)]
    [ConcurrencyCheck]
    public string ActivationHash { get; set; }

    public DateTime? ActivationExpiresAt { get; set; }
}
