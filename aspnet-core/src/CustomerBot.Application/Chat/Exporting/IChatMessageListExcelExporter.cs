using System.Collections.Generic;
using System.Threading.Tasks;
using Abp;
using CustomerBot.Chat.Dto;
using CustomerBot.Dto;

namespace CustomerBot.Chat.Exporting;

public interface IChatMessageListExcelExporter
{
    Task<FileDto> ExportToFile(UserIdentifier user, List<ChatMessageExportDto> messages);
}