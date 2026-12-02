using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;

namespace CustomerBot.Procurement.Dto;

public class InquirySearchInput : PagedResultRequestDto
{
    [StringLength(200)]
    public string Keyword { get; set; }
    public bool? Open { get; set; }
}
