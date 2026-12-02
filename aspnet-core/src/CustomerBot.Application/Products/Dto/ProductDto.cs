using Abp.Application.Services.Dto;
using Abp.AutoMapper;

namespace CustomerBot.Products.Dto;

[AutoMap(typeof(Product))]
public class ProductDto : CreateProductDto, IEntityDto<int>
{
    public int Id { get; set; }
}
