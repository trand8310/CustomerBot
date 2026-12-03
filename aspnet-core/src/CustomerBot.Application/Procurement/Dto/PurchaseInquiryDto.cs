using System;
using System.Collections.Generic;

namespace CustomerBot.Procurement.Dto;

public class PurchaseInquiryDto
{
    public int Id { get; set; }
    public int Revision { get; set; }
    public string Number { get; set; }
    public string Title { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string VoidReason { get; set; }
    public Guid? Version { get; set; }
    public int? InvitedLineCount { get; set; }
    public int? PendingAcceptanceCount { get; set; }
    public int? QuotedLineCount { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanClose { get; set; }
    public bool CanVoid { get; set; }
    public bool SealedBids { get; set; }
    public bool RequiresInvoice { get; set; }
    public string DeliveryAddress { get; set; }
    public string Notes { get; set; }
    public IReadOnlyList<InquiryLineDto> Lines { get; set; } = [];
    public IReadOnlyList<AttachmentDto> Attachments { get; set; } = [];
}
