using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppProcurementAttachments")]
public class ProcurementAttachment : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    public int? InquiryId { get; set; }
    public int? QuoteRevisionId { get; set; }
    [Required, StringLength(200)]
    public string FileName { get; set; }
    [Required]
    public byte[] Content { get; set; }
}
