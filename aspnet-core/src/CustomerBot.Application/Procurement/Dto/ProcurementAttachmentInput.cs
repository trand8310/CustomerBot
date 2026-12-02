using System.ComponentModel.DataAnnotations;
using Abp.Auditing;

namespace CustomerBot.Procurement.Dto;

public class ProcurementAttachmentInput
{
    [Required, StringLength(200)]
    public string FileName { get; set; }

    [Required, MaxLength(1398104)]
    [DisableAuditing]
    public string ContentBase64 { get; set; }
}
