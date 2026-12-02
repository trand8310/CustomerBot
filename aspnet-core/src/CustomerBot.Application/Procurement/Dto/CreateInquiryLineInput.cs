using System;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class CreateInquiryLineInput
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }
    [Range(typeof(decimal), "0.000001", "999999999999.999999")]
    public decimal Quantity { get; set; }
    public DateTime? RequiredDeliveryDate { get; set; }
    [MaxLength(100)]
    public int[] SupplierIds { get; set; }
}
