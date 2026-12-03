using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class SubmitQuoteSheetInput
{
    [Required, MinLength(1), MaxLength(100)]
    public List<SubmitSupplierQuoteInput> Lines { get; set; }
}
