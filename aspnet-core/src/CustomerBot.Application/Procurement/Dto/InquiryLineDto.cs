using System;
using System.Collections.Generic;

namespace CustomerBot.Procurement.Dto;

public class InquiryLineDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; }
    public string Material { get; set; }
    public string Specification { get; set; }
    public string Drawing { get; set; }
    public string Unit { get; set; }
    public decimal? KgPerPiece { get; set; }
    public decimal Quantity { get; set; }
    public DateTime? RequiredDeliveryDate { get; set; }
    public bool Awarded { get; set; }
    public AwardDto Award { get; set; }
    public IReadOnlyList<InvitationDto> Invitations { get; set; } = [];
}
