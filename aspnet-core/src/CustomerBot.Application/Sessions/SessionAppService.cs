using Abp.Auditing;
using CustomerBot.Sessions.Dto;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CustomerBot.Sessions;

public class SessionAppService : CustomerBotAppServiceBase, ISessionAppService
{
    [DisableAuditing]
    public async Task<GetCurrentLoginInformationsOutput> GetCurrentLoginInformations()
    {
        var output = new GetCurrentLoginInformationsOutput
        {
            Application = new ApplicationInfoDto
            {
                Version = AppVersionHelper.Version,
                ReleaseDate = AppVersionHelper.ReleaseDate,
                Features = new Dictionary<string, bool>()
            }
        };

        if (AbpSession.TenantId.HasValue)
        {
            output.Tenant = ObjectMapper.Map<TenantLoginInfoDto>(await GetCurrentTenantAsync());
        }

        if (AbpSession.UserId.HasValue)
        {
            var user = await GetCurrentUserAsync();
            output.User = ObjectMapper.Map<UserLoginInfoDto>(user);
            output.User.Name = user.GetDisplayName();
        }

        return output;
    }
}
