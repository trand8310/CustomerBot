using System.Linq;
using Abp.Authorization;
using Abp.Domain.Repositories;
using CustomerBot.Authorization;
using CustomerBot.Catalog;
using CustomerBot.Catalog.Dto;
using CustomerBot.Products.Dto;

namespace CustomerBot.Products;

[AbpAuthorize(AppPermissions.Pages_Administration_Products)]
public class ProductAppService : CatalogAppServiceBase<Product, ProductDto, CreateProductDto>, IProductAppService
{
    public ProductAppService(IRepository<Product> repository) : base(repository) { }

    protected override IQueryable<Product> CreateFilteredQuery(CatalogListInput input)
    {
        var query = base.CreateFilteredQuery(input);
        var keyword = input.Keyword?.Trim();
        return string.IsNullOrEmpty(keyword) ? query : query.Where(row =>
                row.Name.Contains(keyword) ||
                row.Material.Contains(keyword) ||
                row.Specification.Contains(keyword) ||
                row.Unit.Contains(keyword) ||
                row.Drawing.Contains(keyword));
    }
}
