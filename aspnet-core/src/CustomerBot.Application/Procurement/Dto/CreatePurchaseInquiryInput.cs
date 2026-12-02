using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class CreatePurchaseInquiryInput
{
    [Required, StringLength(200)]
    public string Title { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public bool SealedBids { get; set; }
    public bool RequiresInvoice { get; set; }
    [StringLength(256)]
    public string DeliveryAddress { get; set; }
    [StringLength(2000)]
    public string Notes { get; set; }
    [MaxLength(100)]
    public int[] SupplierIds { get; set; }
    [Required, MinLength(1), MaxLength(100)]
    public List<CreateInquiryLineInput> Lines { get; set; }
    [MaxLength(3)]
    public List<ProcurementAttachmentInput> Attachments { get; set; }
}
