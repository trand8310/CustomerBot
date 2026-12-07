using System;
using System.Threading.Tasks;
using Abp.Application.Services;

namespace CustomerBot.Chat.Attachments;

public interface IChatAttachmentAppService : IApplicationService
{
    Task<ChatAttachmentDto> CreateImageAsync(CreateChatAttachmentInput input);
    Task<ChatAttachmentDto> CreateFileInvitationAsync(CreateChatAttachmentInput input);
    Task<ChatAttachmentDto> AcceptAsync(Guid id);
    Task<ChatAttachmentDto> RejectAsync(Guid id);
    Task<ChatAttachmentDto> CancelAsync(Guid id);
    Task<ChatAttachmentDto> UploadChunkAsync(UploadChatAttachmentChunkInput input);
    Task<ChatAttachmentDto> CompleteUploadAsync(Guid id, int totalChunks, string expectedSha256);
    Task<ChatAttachmentDto> GetAsync(Guid id);
}
