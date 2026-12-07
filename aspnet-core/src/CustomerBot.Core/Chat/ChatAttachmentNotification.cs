using System;

namespace CustomerBot.Chat;

/// <summary>
/// Minimal real-time attachment state notification sent to the two chat participants.
/// </summary>
public sealed class ChatAttachmentNotification
{
    public Guid Id { get; set; }
    public string FileName { get; set; }
    public ChatAttachmentKind Kind { get; set; }
    public ChatAttachmentStatus Status { get; set; }
    public long UploadedBytes { get; set; }
    public long FileSize { get; set; }
}
