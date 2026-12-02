using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppPurchaseInquiries")]
public class PurchaseInquiry : CreationAuditedEntity, IMayHaveTenant, ISoftDelete
{
    public int? TenantId { get; set; }

    [Required, StringLength(40)]
    public string Number { get; set; }
    [Required, StringLength(200)]
    public string Title { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public long? ClosedByUserId { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public long? VoidedByUserId { get; set; }
    [StringLength(1000)]
    public string VoidReason { get; set; }
    public bool IsDeleted { get; set; }
    [ConcurrencyCheck]
    public Guid WriteStamp { get; set; } = Guid.NewGuid();

    public bool IsOpen(DateTimeOffset now) => ClosedAt == null && VoidedAt == null && ClosesAt > now;
    public bool CanRevealQuotes(DateTimeOffset now) => !SealedBids || ClosedAt != null || ClosesAt <= now;

    public bool SealedBids { get; set; }
    public bool RequiresInvoice { get; set; }
    [StringLength(256)]
    public string DeliveryAddress { get; set; }
    [StringLength(2000)]
    public string Notes { get; set; }
}
