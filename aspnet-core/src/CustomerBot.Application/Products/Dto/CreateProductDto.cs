using System.ComponentModel.DataAnnotations;
using Abp.AutoMapper;

namespace CustomerBot.Products.Dto;

[AutoMapTo(typeof(Product))]
public class CreateProductDto
{
    [Required]
    [StringLength(128)]
    public string Name { get; set; }

    [Required]
    [StringLength(100)]
    public string Material { get; set; }

    [Required]
    [StringLength(256)]
    public string Specification { get; set; }

    [Required]
    [StringLength(8)]
    [RegularExpression("^(件|kg|吨)$")]
    public string Unit { get; set; }

    [StringLength(128)]
    public string Drawing { get; set; }

    [Range(typeof(decimal), "0.000001", "999999999999.999999")]
    public decimal? KgPerPiece { get; set; }
}
