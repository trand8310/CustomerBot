using System;

namespace CustomerBot.Procurement.Dto;

public class AwardArchiveDto
{
    public int InquiryId { get; set; }
    public string InquiryNumber { get; set; }
    public string ProductName { get; set; }
    public string SupplierName { get; set; }
    public string AwardedByName { get; set; }
    public int Version { get; set; }
    public string Scope { get; set; }
    public decimal? DeliveredTotal { get; set; }
    public AwardDto Decision { get; set; }
}
