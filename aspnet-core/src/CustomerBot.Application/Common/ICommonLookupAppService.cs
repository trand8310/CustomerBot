using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using CustomerBot.Common.Dto;
 

namespace CustomerBot.Common;

public interface ICommonLookupAppService : IApplicationService
{
    Task<PagedResultDto<FindUsersOutputDto>> FindUsers(FindUsersInput input);

}

