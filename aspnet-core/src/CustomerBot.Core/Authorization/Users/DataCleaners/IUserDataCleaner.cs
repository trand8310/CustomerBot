using Abp;
using System.Threading.Tasks;

namespace CustomerBot.Authorization.Users.DataCleaners;

public interface IUserDataCleaner
{
    Task CleanUserData(UserIdentifier userIdentifier);
}

