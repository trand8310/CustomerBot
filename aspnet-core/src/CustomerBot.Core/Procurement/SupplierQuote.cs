using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Procurement;

[Table("AppSupplierQuotes")]
public class SupplierQuote : CreationAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

    [Required, StringLength(40)]
    public string Number { get; set; }

    public int InvitationId { get; set; }
    public int CurrentVersion { get; set; }
}
