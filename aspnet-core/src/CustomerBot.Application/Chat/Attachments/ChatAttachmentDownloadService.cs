using System;
using System.IO;
using System.Threading.Tasks;
using Abp;
using Abp.Authorization;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Runtime.Session;
using Abp.UI;

namespace CustomerBot.Chat.Attachments;

[AbpAuthorize]
public class ChatAttachmentDownloadService : CustomerBotAppServiceBase, IChatAttachmentDownloadService
{
    private readonly IRepository<ChatAttachment, Guid> _attachments;
    private readonly IChatAttachmentStorage _storage;
    private readonly IUnitOfWorkManager _uow;
    private readonly IAbpSession _session;

    public ChatAttachmentDownloadService(
        IRepository<ChatAttachment, Guid> attachments,
        IChatAttachmentStorage storage,
        IUnitOfWorkManager uow,
        IAbpSession session)
    {
        _attachments = attachments;
        _storage = storage;
        _uow = uow;
        _session = session;
    }

    public virtual async Task<ChatAttachmentDownload> OpenReadAsync(Guid id)
    {
        if (id == Guid.Empty)
            throw new UserFriendlyException("Invalid attachment identifier.");

        Stream content;
        string fileName;
        string contentType;
        long length;

        using (var unit = _uow.Begin())
        {
            var userId = _session.GetUserId();
            var tenantId = _session.TenantId;
            ChatAttachment attachment;

            using (_uow.Current.SetTenantId(tenantId))
            {
                attachment = await _attachments.FirstOrDefaultAsync(row =>
                    row.SharedAttachmentId == id &&
                    row.TenantId == tenantId &&
                    row.OwnerUserId == userId);
            }

            if (attachment == null)
                throw new UserFriendlyException("Attachment was not found or access was denied.");

            if (attachment.Status != ChatAttachmentStatus.Available &&
                attachment.Status != ChatAttachmentStatus.Completed)
                throw new UserFriendlyException("This attachment is not available for download.");

            if (string.IsNullOrWhiteSpace(attachment.Sha256) || attachment.FileSize <= 0)
                throw new UserFriendlyException("Attachment integrity information is missing.");

            fileName = Path.GetFileName(attachment.FileName);
            contentType = attachment.Kind == ChatAttachmentKind.Image
                ? attachment.ContentType
                : "application/octet-stream";
            length = attachment.FileSize;

            try
            {
                content = await _storage.OpenReadAsync(attachment.StorageKey);
            }
            catch (FileNotFoundException)
            {
                throw new UserFriendlyException("Attachment content is no longer available.");
            }

            if (content.Length != length)
            {
                await content.DisposeAsync();
                throw new UserFriendlyException("Attachment content length validation failed.");
            }

            await unit.CompleteAsync();
        }

        return new ChatAttachmentDownload(content, fileName, contentType, length);
    }
}
