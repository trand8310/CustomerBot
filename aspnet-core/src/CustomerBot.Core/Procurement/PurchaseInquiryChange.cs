using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppPurchaseInquiryChanges")]
public class PurchaseInquiryChange : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }
    public int InquiryId { get; set; }
    [Required, StringLength(24)]
    public string Action { get; set; }
    [Required, StringLength(200)]
    public string ActorName { get; set; }
    [Required]
    public string SnapshotJson { get; set; }
}
