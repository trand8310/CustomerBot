using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace CustomerBot.Products;

[Table("AppProducts")]
public class Product : FullAuditedEntity, IMayHaveTenant
{
    public int? TenantId { get; set; }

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
