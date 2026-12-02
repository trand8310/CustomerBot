using System;

namespace CustomerBot.Procurement.Dto;

public class AwardDto
{
    public int Id { get; set; }
    public int LineId { get; set; }
    public int QuoteRevisionId { get; set; }
    public int SupplierId { get; set; }
    public string Reason { get; set; }
    public DateTimeOffset AwardedAt { get; set; }
    public long AwardedByUserId { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public long? AcceptedByUserId { get; set; }
}
