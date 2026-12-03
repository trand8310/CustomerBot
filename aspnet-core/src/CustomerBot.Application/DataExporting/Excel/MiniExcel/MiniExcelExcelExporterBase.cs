using Abp.AspNetZeroCore.Net;
using Abp.Dependency;
using CustomerBot.AbpZeroTemplate;
using CustomerBot.Dto;
using CustomerBot.Storage;
using MiniExcelLibs;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace CustomerBot.DataExporting.Excel.MiniExcel;

public abstract class MiniExcelExcelExporterBase : CustomerBotServiceBase, ITransientDependency
{
    private readonly ITempFileCacheManager _tempFileCacheManager;

    protected MiniExcelExcelExporterBase(ITempFileCacheManager tempFileCacheManager)
    {
        _tempFileCacheManager = tempFileCacheManager;
    }

    protected async Task<FileDto> CreateExcelPackageAsync(string fileName, List<Dictionary<string, object>> items)
    {
        var file = new FileDto(fileName, MimeTypeNames.ApplicationVndOpenxmlformatsOfficedocumentSpreadsheetmlSheet);

        await SaveAsync(items, file);

        return file;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="items"></param>
    /// <param name="file"></param>
    protected virtual async Task SaveAsync(List<Dictionary<string, object>> items, FileDto file)
    {
        using (var stream = new MemoryStream())
        {
            await stream.SaveAsAsync(items);
            _tempFileCacheManager.SetFile(file.FileToken, stream.ToArray());
        }
    }
}