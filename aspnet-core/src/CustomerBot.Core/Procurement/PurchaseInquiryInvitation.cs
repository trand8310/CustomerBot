using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppPurchaseInquiryInvitations")]
public class PurchaseInquiryInvitation : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    public int LineId { get; set; }
    public int SupplierId { get; set; }
    [Required, StringLength(128)]
    public string SupplierName { get; set; }
    public DateTimeOffset? DeclinedAt { get; set; }
    public DateTimeOffset? DeadlineReminderSentAt { get; set; }
}
