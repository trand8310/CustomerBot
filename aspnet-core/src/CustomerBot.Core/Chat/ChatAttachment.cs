using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using Abp.UI;

namespace CustomerBot.Chat;

public enum ChatAttachmentKind
{
    Image = 1,
    File = 2
}

public enum ChatAttachmentStatus
{
    Offered = 1,
    Accepted = 2,
    Rejected = 3,
    Uploading = 4,
    Available = 5,
    Completed = 6,
    Expired = 7,
    Cancelled = 8,
    Failed = 9
}

[Table("AppChatAttachments")]
public class ChatAttachment : Entity<Guid>, IHasCreationTime, IMayHaveTenant
{
    public int? TenantId { get; set; }

    // Identifies the participant who owns this tenant-local metadata row.
    public long OwnerUserId { get; set; }

    // Shared identifier links the sender and receiver metadata rows.
    public Guid SharedAttachmentId { get; set; }

    public int? SenderTenantId { get; set; }
    public long SenderUserId { get; set; }
    public int? ReceiverTenantId { get; set; }
    public long ReceiverUserId { get; set; }

    [Required, StringLength(255)]
    public string FileName { get; set; }

    [Required, StringLength(128)]
    public string ContentType { get; set; }

    public long FileSize { get; set; }
    public ChatAttachmentKind Kind { get; set; }
    public ChatAttachmentStatus Status { get; set; }

    [StringLength(100)]
    public string StorageKey { get; set; }

    [StringLength(64)]
    public string Sha256 { get; set; }

    public int ChunkSize { get; set; }
    public int TotalChunks { get; set; }
    public int NextChunkIndex { get; set; }
    public long UploadedBytes { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    protected ChatAttachment()
    {
    }

    public ChatAttachment(Guid id, Guid sharedAttachmentId, int? tenantId, long ownerUserId,
        int? senderTenantId, long senderUserId, int? receiverTenantId, long receiverUserId,
        string fileName, string contentType, long fileSize, ChatAttachmentKind kind,
        ChatAttachmentStatus status, int chunkSize, DateTime creationTime, DateTime? expiresAt)
    {
        Id = id;
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        SharedAttachmentId = sharedAttachmentId;
        SenderTenantId = senderTenantId;
        SenderUserId = senderUserId;
        ReceiverTenantId = receiverTenantId;
        ReceiverUserId = receiverUserId;
        FileName = fileName;
        ContentType = contentType;
        FileSize = fileSize;
        Kind = kind;
        Status = status;
        ChunkSize = chunkSize;
        CreationTime = creationTime;
        ExpiresAt = expiresAt;
        StorageKey = sharedAttachmentId.ToString("N");
        TotalChunks = fileSize > 0 && chunkSize > 0
            ? checked((int)((fileSize + chunkSize - 1) / chunkSize))
            : 0;
    }

    public void Accept(DateTime now)
    {
        if (Kind != ChatAttachmentKind.File || Status != ChatAttachmentStatus.Offered)
            throw new UserFriendlyException("This file invitation cannot be accepted.");
        if (ExpiresAt.HasValue && ExpiresAt.Value <= now)
            throw new UserFriendlyException("This file invitation has expired.");
        Status = ChatAttachmentStatus.Accepted;
        AcceptedAt = now;
    }

    public void StartUpload()
    {
        if (Status == ChatAttachmentStatus.Uploading)
            return;
        if (Kind == ChatAttachmentKind.File && Status != ChatAttachmentStatus.Accepted)
            throw new UserFriendlyException("The receiver must accept this file before upload.");
        if (Kind == ChatAttachmentKind.Image && Status != ChatAttachmentStatus.Uploading)
            throw new UserFriendlyException("This image is not ready for upload.");
        Status = ChatAttachmentStatus.Uploading;
    }

    public void Reject()
    {
        if (Kind != ChatAttachmentKind.File || Status != ChatAttachmentStatus.Offered)
            throw new UserFriendlyException("This file invitation cannot be rejected.");
        Status = ChatAttachmentStatus.Rejected;
    }

    public void Cancel()
    {
        if (Status == ChatAttachmentStatus.Available || Status == ChatAttachmentStatus.Completed ||
            Status == ChatAttachmentStatus.Rejected || Status == ChatAttachmentStatus.Expired ||
            Status == ChatAttachmentStatus.Cancelled)
            throw new UserFriendlyException("This attachment can no longer be cancelled.");
        Status = ChatAttachmentStatus.Cancelled;
    }

    public void RecordChunk(int chunkIndex, int bytes)
    {
        if (Status != ChatAttachmentStatus.Uploading)
            throw new UserFriendlyException("The attachment is not ready for upload.");
        if (chunkIndex != NextChunkIndex)
            throw new UserFriendlyException($"Expected upload chunk {NextChunkIndex}.");
        if (bytes <= 0 || bytes > ChunkSize || UploadedBytes + bytes > FileSize)
            throw new UserFriendlyException("Invalid attachment chunk size.");
        var expectedBytes = (int)Math.Min(ChunkSize, FileSize - UploadedBytes);
        if (bytes != expectedBytes)
            throw new UserFriendlyException("The attachment chunk has an unexpected size.");
        UploadedBytes += bytes;
        NextChunkIndex++;
    }

    public void CompleteUpload(int totalChunks, long actualLength, string sha256, DateTime now)
    {
        if (Status != ChatAttachmentStatus.Uploading || totalChunks <= 0 ||
            totalChunks != TotalChunks || totalChunks != NextChunkIndex ||
            UploadedBytes != FileSize || actualLength != FileSize)
            throw new UserFriendlyException("The attachment upload is incomplete or invalid.");
        if (string.IsNullOrWhiteSpace(sha256) || sha256.Length != 64)
            throw new UserFriendlyException("The attachment checksum is invalid.");
        TotalChunks = totalChunks;
        Sha256 = sha256;
        Status = ChatAttachmentStatus.Available;
        CompletedAt = now;
    }

    public void MarkDownloaded(DateTime now)
    {
        if (Status != ChatAttachmentStatus.Available && Status != ChatAttachmentStatus.Completed)
            throw new UserFriendlyException("This attachment is not available for download.");
        Status = ChatAttachmentStatus.Completed;
    }

    public void MarkFailed()
    {
        if (Status != ChatAttachmentStatus.Cancelled && Status != ChatAttachmentStatus.Rejected)
            Status = ChatAttachmentStatus.Failed;
    }

    public void MarkExpired()
    {
        if (Status == ChatAttachmentStatus.Offered)
            Status = ChatAttachmentStatus.Expired;
    }
}
