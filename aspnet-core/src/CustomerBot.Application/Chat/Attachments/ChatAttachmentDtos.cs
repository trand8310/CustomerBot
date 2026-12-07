using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;

namespace CustomerBot.Chat.Attachments;

public class CreateChatAttachmentInput
{
    [Required, StringLength(255)]
    public string FileName { get; set; }

    [Required, StringLength(128)]
    public string ContentType { get; set; }

    [Range(1, 524288000)]
    public long FileSize { get; set; }

    public ChatAttachmentKind Kind { get; set; }

    [Required]
    public long UserId { get; set; }

    public int? TenantId { get; set; }
}

public class UploadChatAttachmentChunkInput
{
    public Guid AttachmentId { get; set; }
    public int ChunkIndex { get; set; }
    [Required]
    public string ContentBase64 { get; set; }
}

public class ChatAttachmentDto : EntityDto<Guid>
{
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public long FileSize { get; set; }
    public ChatAttachmentKind Kind { get; set; }
    public ChatAttachmentStatus Status { get; set; }
    public long UploadedBytes { get; set; }
    public int ChunkSize { get; set; }
    public int NextChunkIndex { get; set; }
    public string Sha256 { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class ChatAttachmentNotification
{
    public Guid Id { get; set; }
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public long FileSize { get; set; }
    public ChatAttachmentKind Kind { get; set; }
    public ChatAttachmentStatus Status { get; set; }
    public long UploadedBytes { get; set; }
    public long SenderUserId { get; set; }
    public int? SenderTenantId { get; set; }
    public long ReceiverUserId { get; set; }
    public int? ReceiverTenantId { get; set; }
}
