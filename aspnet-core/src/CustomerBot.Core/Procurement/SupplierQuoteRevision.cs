using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppSupplierQuoteRevisions")]
public class SupplierQuoteRevision : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    public int QuoteId { get; set; }
    [StringLength(40)]
    public string QuoteNumber { get; set; }
    public int Version { get; set; }
    public long SubmittedByUserId { get; set; }
    [Required, StringLength(128)]
    public string SubmittedByName { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public bool IsWithdrawn { get; set; }
    [StringLength(8)]
    public string Unit { get; set; }
    public decimal NetPrice { get; set; }
    public decimal TaxRate { get; set; }
    public decimal Freight { get; set; }
    [StringLength(20)]
    public string Scope { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    [StringLength(1000)]
    public string Notes { get; set; }
}
