using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class SubmitSupplierQuoteInput : QuoteVersionInput
{
    [Required, RegularExpression("^(件|kg|吨)$")]
    public string Unit { get; set; }
    [Range(typeof(decimal), "0.000001", "9999999999.999999")]
    public decimal NetPrice { get; set; }
    [Range(typeof(decimal), "0", "100")]
    public decimal TaxRate { get; set; }
    [Range(typeof(decimal), "0", "99999999999999.99")]
    public decimal Freight { get; set; }
    [Required, RegularExpression("^(包工包料|来料加工)$")]
    public string Scope { get; set; }
    public DateTime DeliveryDate { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    [StringLength(1000)]
    public string Notes { get; set; }
    [MaxLength(3)]
    public List<ProcurementAttachmentInput> Attachments { get; set; }
}
