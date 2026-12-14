using Abp.Application.Services;
using CustomerBot.Sessions.Dto;
using CustomerBot.Users.Dto;
using System.Threading.Tasks;

namespace CustomerBot.Sessions;

public interface ISessionAppService : IApplicationService
{
    Task<GetCurrentLoginInformationsOutput> GetCurrentLoginInformations();
    Task ChangeLanguage(ChangeUserLanguageDto input);
    Task ChangeGravatarPreference(ChangeGravatarPreferenceInput input);
}
