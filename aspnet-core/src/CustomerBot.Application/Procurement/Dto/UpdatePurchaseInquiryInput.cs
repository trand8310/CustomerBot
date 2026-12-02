using System;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class UpdatePurchaseInquiryInput : CreatePurchaseInquiryInput
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }
    public Guid Version { get; set; }
    [MaxLength(3)]
    public int[] RetainAttachmentIds { get; set; }
}
