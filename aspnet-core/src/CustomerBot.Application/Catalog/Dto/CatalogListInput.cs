using Abp.Application.Services.Dto;

namespace CustomerBot.Catalog.Dto;

public class CatalogListInput : PagedResultRequestDto
{
    public string Keyword { get; set; }
}
