using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System;
using Abp.Domain.Entities;
using CustomerBot.Authorization.Users;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Suppliers;

[Table("AppSuppliers")]
public class Supplier : FullAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    [ConcurrencyCheck]
    public long? AccountUserId { get; set; }

    public User AccountUser { get; set; }

    [StringLength(64)]
    [ConcurrencyCheck]
    public string ActivationHash { get; set; }

    public DateTime? ActivationExpiresAt { get; set; }

    [Required]
    [StringLength(128)]
    public string Name { get; set; }

    [Required]
    [StringLength(100)]
    public string Contact { get; set; }

    [Required]
    [StringLength(64)]
    public string Phone { get; set; }

    [Required]
    [StringLength(512)]
    public string Capabilities { get; set; }

    [StringLength(256)]
    public string Terms { get; set; }
}
