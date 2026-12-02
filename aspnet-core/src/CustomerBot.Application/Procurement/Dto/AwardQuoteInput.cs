using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class AwardQuoteInput
{
    [Range(1, int.MaxValue)]
    public int QuoteRevisionId { get; set; }
    [Required, StringLength(1000)]
    public string Reason { get; set; }
}
