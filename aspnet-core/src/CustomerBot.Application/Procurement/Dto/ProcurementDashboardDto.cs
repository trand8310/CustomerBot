using System;
using System.Collections.Generic;

namespace CustomerBot.Procurement.Dto;

public class ProcurementDashboardDto
{
    public int Waiting { get; set; }
    public int Quoted { get; set; }
    public int Awarded { get; set; }
    public int Closed { get; set; }
    public List<DashboardInquiryDto> Pending { get; set; }
    public List<DashboardDayDto> Trend { get; set; }
}

public class DashboardInquiryDto
{
    public int InquiryId { get; set; }
    public string Number { get; set; }
    public string Title { get; set; }
    public string ProductName { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? RequiredDeliveryDate { get; set; }
    public DateTimeOffset ClosesAt { get; set; }
    public bool Quoted { get; set; }
}

public class DashboardDayDto
{
    public string Date { get; set; }
    public int Inquiries { get; set; }
    public int Offers { get; set; }
}
