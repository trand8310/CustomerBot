using System;
using System.Collections.Generic;

namespace CustomerBot.Procurement.Dto;

public class QuoteDto
{
    public int Id { get; set; }
    public int InquiryId { get; set; }
    public string QuoteNumber { get; set; }
    public string InquiryNumber { get; set; }
    public int LineId { get; set; }
    public string ProductName { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; }
    public bool IsLowest { get; set; }
    public int Version { get; set; }
    public bool IsWithdrawn { get; set; }
    public long SubmittedByUserId { get; set; }
    public string SubmittedByName { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public string Unit { get; set; }
    public decimal NetPrice { get; set; }
    public decimal TaxRate { get; set; }
    public decimal Freight { get; set; }
    public string Scope { get; set; }
    public DateTime? DeliveryDate { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public string Notes { get; set; }
    public decimal? DeliveredTotal { get; set; }
    public IReadOnlyList<AttachmentDto> Attachments { get; set; } = [];
}
