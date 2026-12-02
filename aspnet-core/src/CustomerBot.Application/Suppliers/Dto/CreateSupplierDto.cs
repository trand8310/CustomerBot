using System.ComponentModel.DataAnnotations;
using Abp.AutoMapper;

namespace CustomerBot.Suppliers.Dto;

[AutoMapTo(typeof(Supplier))]
public class CreateSupplierDto
{
    public SupplierAccountInput Account { get; set; }

    [Required]
    [StringLength(128)]
    public string Name { get; set; }

    [Required]
    [StringLength(100)]
    public string Contact { get; set; }

    [Required]
    [StringLength(64)]
    public string Phone { get; set; }

    [Required]
    [StringLength(512)]
    public string Capabilities { get; set; }

    [StringLength(256)]
    public string Terms { get; set; }
}
