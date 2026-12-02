using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class QuoteSearchInput : InquirySearchInput
{
    [Range(1, int.MaxValue)]
    public int? LineId { get; set; }
    [Range(1, int.MaxValue)]
    public int? SupplierId { get; set; }
}
