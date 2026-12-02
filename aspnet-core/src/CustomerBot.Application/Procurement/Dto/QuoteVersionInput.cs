using System;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Procurement.Dto;

public class QuoteVersionInput
{
    [Range(1, int.MaxValue)]
    public int LineId { get; set; }
    [Range(0, int.MaxValue - 1)]
    public int ExpectedVersion { get; set; }
}
