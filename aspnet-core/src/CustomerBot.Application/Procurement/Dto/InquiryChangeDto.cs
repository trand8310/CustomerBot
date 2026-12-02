using System;

namespace CustomerBot.Procurement.Dto;

public class InquiryChangeDto
{
    public int Id { get; set; }
    public string Action { get; set; }
    public string ActorName { get; set; }
    public DateTime At { get; set; }
    public string SnapshotJson { get; set; }
}
