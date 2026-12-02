using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppPurchaseAwards")]
public class PurchaseAward : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    public int LineId { get; set; }
    public int QuoteRevisionId { get; set; }
    public long AwardedByUserId { get; set; }
    public DateTimeOffset AwardedAt { get; set; }
    [Required, StringLength(1000)]
    public string Reason { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public long? AcceptedByUserId { get; set; }
}
