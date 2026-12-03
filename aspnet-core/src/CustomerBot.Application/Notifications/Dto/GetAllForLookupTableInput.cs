using Abp.Application.Services.Dto;

namespace CustomerBot.Notifications.Dto;

public class GetAllForLookupTableInput : PagedAndSortedResultRequestDto
{
    public string Filter { get; set; }
}

