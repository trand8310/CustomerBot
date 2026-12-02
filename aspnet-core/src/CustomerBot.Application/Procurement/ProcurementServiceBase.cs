using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Entities;
using Abp.UI;
using CustomerBot.Procurement.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

public abstract class ProcurementServiceBase : CustomerBotAppServiceBase
{
    protected ProcurementServiceBase(ProcurementRepository data, ProcurementReadModel read)
    {
        Data = data;
        Read = read;
    }

    protected ProcurementRepository Data { get; }
    protected ProcurementReadModel Read { get; }

    protected async Task LockInquiry(PurchaseInquiry inquiry)
    {
        // Serialize lifecycle, invitation, quote and award mutations for this inquiry.
        inquiry.WriteStamp = Guid.NewGuid();
        try
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new UserFriendlyException("该询价已被更新，请刷新后重试。");
        }
    }

    protected static List<ProcurementAttachment> ParseAttachments(IEnumerable<ProcurementAttachmentInput> inputs)
    {
        var attachments = new List<ProcurementAttachment>();
        foreach (var input in inputs ?? [])
        {
            if (input == null || string.IsNullOrWhiteSpace(input.FileName) || input.FileName.Any(char.IsControl) ||
                input.FileName.Contains('/') || input.FileName.Contains('\\'))
                throw new UserFriendlyException("请使用有效的附件文件名。");
            byte[] content;
            try
            {
                content = Convert.FromBase64String(input.ContentBase64 ?? "");
            }
            catch (FormatException)
            {
                throw new UserFriendlyException("附件内容不是有效的 Base64。");
            }
            if (content.Length == 0 || content.Length > 1024 * 1024)
                throw new UserFriendlyException("附件大小须在 1 MB 以内。");
            attachments.Add(new ProcurementAttachment { FileName = input.FileName.Trim(), Content = content });
        }
        if (attachments.Count > 3) throw new UserFriendlyException("每次最多上传 3 个附件。");
        return attachments;
    }

    protected IQueryable<ProcurementAttachment> Files(int id) =>
        Data.ForTenant(Data.Attachments).Where(row => row.Id == id);

    protected static async Task<AttachmentContentDto> ReadFile(IQueryable<ProcurementAttachment> allowed, int id)
    {
        var file = await allowed.FirstOrDefaultAsync() ?? throw new EntityNotFoundException(typeof(ProcurementAttachment), id);
        return new AttachmentContentDto { Id = file.Id, FileName = file.FileName, ContentBase64 = Convert.ToBase64String(file.Content) };
    }
}
