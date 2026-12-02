using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppPurchaseInquiryLines")]
public class PurchaseInquiryLine : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    public int InquiryId { get; set; }
    public int ProductId { get; set; }
    [Required, StringLength(128)]
    public string ProductName { get; set; }
    [Required, StringLength(100)]
    public string Material { get; set; }
    [Required, StringLength(256)]
    public string Specification { get; set; }
    [StringLength(128)]
    public string Drawing { get; set; }
    [Required, StringLength(8)]
    public string Unit { get; set; }
    public decimal? KgPerPiece { get; set; }
    public decimal Quantity { get; set; }
    public DateTime? RequiredDeliveryDate { get; set; }
    [ConcurrencyCheck]
    public Guid WriteStamp { get; set; } = Guid.NewGuid();
}
