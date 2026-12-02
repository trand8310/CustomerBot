using Abp.Application.Services;
using CustomerBot.Catalog.Dto;
using CustomerBot.Products.Dto;

namespace CustomerBot.Products;

public interface IProductAppService : IAsyncCrudAppService<ProductDto, int, CatalogListInput, CreateProductDto, ProductDto>
{
}
