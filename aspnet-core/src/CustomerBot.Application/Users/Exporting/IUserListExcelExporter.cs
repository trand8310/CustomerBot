using System.Collections.Generic;
using System.Threading.Tasks;
using CustomerBot.Authorization.Users.Dto;
using CustomerBot.Dto;

namespace CustomerBot.Authorization.Users.Exporting;

public interface IUserListExcelExporter
{
    Task<FileDto> ExportToFile(List<UserListDto> userListDtos, List<string> selectedColumns);
}