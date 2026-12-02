using System;

namespace CustomerBot.Procurement.Dto;

public class InvitationDto
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; }
    public DateTimeOffset? DeclinedAt { get; set; }
    public QuoteDto Quote { get; set; }
}
