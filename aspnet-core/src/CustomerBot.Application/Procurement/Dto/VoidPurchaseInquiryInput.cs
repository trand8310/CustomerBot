using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;

namespace CustomerBot.Procurement.Dto;

public class VoidPurchaseInquiryInput : EntityDto
{
    [Required, StringLength(1000)]
    public string Reason { get; set; }
}
