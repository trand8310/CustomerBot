using Abp.Application.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace CustomerBot.Chat.Attachments;

public interface IChatAttachmentDownloadService: IApplicationService
{
    Task<ChatAttachmentDownload> OpenReadAsync(Guid id);
}

public sealed class ChatAttachmentDownload
{
    public Stream Content { get; }
    public string FileName { get; }
    public string ContentType { get; }
    public long Length { get; }

    public ChatAttachmentDownload(Stream content, string fileName, string contentType, long length)
    {
        Content = content;
        FileName = fileName;
        ContentType = contentType;
        Length = length;
    }
}
