using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;
using Abp;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.RealTime;
using Abp.Runtime.Session;
using Abp.Timing;
using Abp.UI;
using CustomerBot.Authorization.Users;
using AttachmentNotification = CustomerBot.Chat.ChatAttachmentNotification;
using CustomerBot.Friendships;
using CustomerBot.Friendships.Cache;

namespace CustomerBot.Chat.Attachments;

[AbpAuthorize]
[UnitOfWork(IsDisabled = true)]
public class ChatAttachmentAppService : CustomerBotAppServiceBase, IChatAttachmentAppService
{
    private const int ChunkSize = 4 * 1024 * 1024;
    private const long MaxFileSize = 500L * 1024 * 1024;
    private const long MaxImageSize = 20L * 1024 * 1024;

    // Bounded process-local locks protect storage and state transitions in a single-host deployment.
    // A distributed lock is required before deploying multiple independent application instances.
    private static readonly SemaphoreSlim[] Gates = Enumerable.Range(0, 128)
        .Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private readonly IRepository<ChatAttachment, Guid> _attachments;
    private readonly IRepository<ChatMessage, long> _messages;
    private readonly IChatAttachmentStorage _storage;
    private readonly IUnitOfWorkManager _uow;
    private readonly IFriendshipManager _friendships;
    private readonly IChatFeatureChecker _features;
    private readonly UserManager _users;
    private readonly IUserFriendsCache _friendsCache;
    private readonly IOnlineClientManager _onlineClients;
    private readonly IChatCommunicator _communicator;

    public ChatAttachmentAppService(
        IRepository<ChatAttachment, Guid> attachments,
        IRepository<ChatMessage, long> messages,
        IChatAttachmentStorage storage,
        IUnitOfWorkManager uow,
        IFriendshipManager friendships,
        IChatFeatureChecker features,
        UserManager users,
        IUserFriendsCache friendsCache,
        IOnlineClientManager onlineClients,
        IChatCommunicator communicator)
    {
        _attachments = attachments;
        _messages = messages;
        _storage = storage;
        _uow = uow;
        _friendships = friendships;
        _features = features;
        _users = users;
        _friendsCache = friendsCache;
        _onlineClients = onlineClients;
        _communicator = communicator;
    }

    public virtual Task<ChatAttachmentDto> CreateImageAsync(CreateChatAttachmentInput input)
        => CreateAsync(input, ChatAttachmentKind.Image);

    public virtual Task<ChatAttachmentDto> CreateFileInvitationAsync(CreateChatAttachmentInput input)
        => CreateAsync(input, ChatAttachmentKind.File);

    private async Task<ChatAttachmentDto> CreateAsync(CreateChatAttachmentInput input, ChatAttachmentKind kind)
    {
        var sender = AbpSession.ToUserIdentifier();
        if (sender == null || input == null || input.UserId <= 0 ||
            (sender.UserId == input.UserId && sender.TenantId == input.TenantId))
            throw new UserFriendlyException("Invalid chat recipient.");

        var receiver = new UserIdentifier(input.TenantId, input.UserId);
        var fileName = Path.GetFileName((input.FileName ?? string.Empty).Replace('\\', '/')).Trim();
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255 || fileName.Any(char.IsControl) ||
            fileName == "." || fileName == "..")
            throw new UserFriendlyException("Invalid attachment file name.");

        if (input.FileSize <= 0 || input.FileSize > (kind == ChatAttachmentKind.Image ? MaxImageSize : MaxFileSize))
            throw new UserFriendlyException("Attachment exceeds the permitted file size.");

        var contentType = kind == ChatAttachmentKind.Image
            ? NormalizeImageType(input.ContentType) : "application/octet-stream";
        var now = Clock.Now;
        var sharedId = Guid.NewGuid();
        var status = kind == ChatAttachmentKind.Image ? ChatAttachmentStatus.Uploading : ChatAttachmentStatus.Offered;
        var outgoing = new ChatAttachment(Guid.NewGuid(), sharedId, sender.TenantId, sender.UserId,
            sender.TenantId, sender.UserId, receiver.TenantId, receiver.UserId,
            fileName, contentType, input.FileSize, kind, status, ChunkSize, now, now.AddHours(24));
        var incoming = new ChatAttachment(Guid.NewGuid(), sharedId, receiver.TenantId, receiver.UserId,
            sender.TenantId, sender.UserId, receiver.TenantId, receiver.UserId,
            fileName, contentType, input.FileSize, kind, status, ChunkSize, now, now.AddHours(24));

        // A server-generated shared message identifier links both attachment rows to the existing chat history.
        var label = kind == ChatAttachmentKind.Image ? "[Image]" : "[File]";
        var sentMessage = new ChatMessage(sender, receiver, ChatSide.Sender, label,
            ChatMessageReadState.Read, sharedId, ChatMessageReadState.Unread);
        var receivedMessage = new ChatMessage(receiver, sender, ChatSide.Receiver, label,
            ChatMessageReadState.Unread, sharedId, ChatMessageReadState.Read);

        using (var unit = _uow.Begin(TransactionScopeOption.RequiresNew))
        {
            await EnsureChatAllowedAsync(sender, receiver);
            using (_uow.Current.SetTenantId(sender.TenantId))
            {
                await _attachments.InsertAsync(outgoing);
                await _messages.InsertAsync(sentMessage);
                await _uow.Current.SaveChangesAsync();
            }
            using (_uow.Current.SetTenantId(receiver.TenantId))
            {
                await _attachments.InsertAsync(incoming);
                await _messages.InsertAsync(receivedMessage);
                await _uow.Current.SaveChangesAsync();
            }
            await unit.CompleteAsync();
        }

        try { _friendsCache.IncreaseUnreadMessageCount(receiver, sender, 1); }
        catch (Exception ex) { Logger.Warn("Unable to refresh attachment unread count.", ex); }
        await NotifyMessageAsync(sender, sentMessage);
        await NotifyMessageAsync(receiver, receivedMessage);
        return ToDto(outgoing);
    }

    private async Task EnsureChatAllowedAsync(UserIdentifier sender, UserIdentifier receiver)
    {
        _features.CheckChatFeatures(sender.TenantId, receiver.TenantId);
        var target = _users.GetUserOrNull(receiver);
        if (target == null || !target.IsActive)
            throw new UserFriendlyException("Chat recipient is unavailable.");
        var first = await _friendships.GetFriendshipOrNullAsync(sender, receiver);
        var second = await _friendships.GetFriendshipOrNullAsync(receiver, sender);
        if (first?.State != FriendshipState.Accepted || second?.State != FriendshipState.Accepted)
            throw new UserFriendlyException("An accepted friendship is required to send attachments.");
    }

    private async Task NotifyMessageAsync(UserIdentifier user, ChatMessage message)
    {
        try
        {
            await _communicator.SendMessageToClient(await _onlineClients.GetAllByUserIdAsync(user), message);
        }
        catch (Exception ex) { Logger.Warn("Unable to deliver chat attachment notification.", ex); }
    }

    public virtual Task<ChatAttachmentDto> AcceptAsync(Guid id)
        => ChangeAsync(id, false, async row =>
        {
            await EnsureChatAllowedAsync(Sender(row), Receiver(row));
            if (row.Status == ChatAttachmentStatus.Accepted) return;
            row.Accept(Clock.Now);
            row.ExpiresAt = Clock.Now.AddHours(24);
        });

    public virtual Task<ChatAttachmentDto> RejectAsync(Guid id)
        => ChangeAsync(id, false, row =>
        {
            if (row.Status != ChatAttachmentStatus.Rejected) row.Reject();
            return Task.CompletedTask;
        });

    public virtual Task<ChatAttachmentDto> CancelAsync(Guid id)
        => ChangeAsync(id, true, row =>
        {
            if (row.Status != ChatAttachmentStatus.Cancelled) row.Cancel();
            return Task.CompletedTask;
        });

    [DisableAuditing]
    public virtual Task<ChatAttachmentDto> UploadChunkAsync(UploadChatAttachmentChunkInput input)
    {
        if (input == null || input.ChunkIndex < 0 || string.IsNullOrEmpty(input.ContentBase64) ||
            input.ContentBase64.Length > 4 * ((ChunkSize + 2) / 3))
            throw new UserFriendlyException("Invalid attachment chunk.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(input.ContentBase64); }
        catch (FormatException) { throw new UserFriendlyException("Invalid attachment encoding."); }

        return ChangeAsync(input.AttachmentId, true, async row =>
        {
            await EnsureChatAllowedAsync(Sender(row), Receiver(row));
            EnsureNotExpired(row);
            row.StartUpload();
            if (input.ChunkIndex < row.NextChunkIndex) return;

            // Persist the chunk before advancing the database offset. If disk I/O fails,
            // the transaction must not commit progress for a chunk that does not exist.
            // Rewriting the same chunk is safe when the database transaction later rolls back.
            await _storage.WriteChunkAsync(row.StorageKey, input.ChunkIndex, bytes);
            row.RecordChunk(input.ChunkIndex, bytes.Length);
        });
    }

    public virtual Task<ChatAttachmentDto> CompleteUploadAsync(Guid id, int totalChunks, string expectedSha256)
    {
        // The server calculates SHA-256 after assembling all chunks. A client checksum
        // is optional because Web Crypto cannot incrementally hash large files.
        if (!string.IsNullOrWhiteSpace(expectedSha256) &&
            (expectedSha256.Length != 64 || !expectedSha256.All(Uri.IsHexDigit)))
            throw new UserFriendlyException("The supplied SHA-256 checksum is invalid.");

        return ChangeAsync(id, true, async row =>
        {
            if (row.Status == ChatAttachmentStatus.Available || row.Status == ChatAttachmentStatus.Completed)
            {
                if (!string.IsNullOrWhiteSpace(expectedSha256) &&
                    !string.Equals(row.Sha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new UserFriendlyException("Attachment checksum mismatch.");
                return;
            }
            await EnsureChatAllowedAsync(Sender(row), Receiver(row));
            EnsureNotExpired(row);
            if (row.Status != ChatAttachmentStatus.Uploading || totalChunks != row.TotalChunks ||
                row.NextChunkIndex != totalChunks || row.UploadedBytes != row.FileSize)
                throw new UserFriendlyException("The attachment upload is incomplete.");

            var result = await _storage.CompleteAsync(row.StorageKey, totalChunks);
            if (result.Length != row.FileSize ||
                (!string.IsNullOrWhiteSpace(expectedSha256) &&
                 !string.Equals(result.Sha256, expectedSha256, StringComparison.OrdinalIgnoreCase)))
            {
                row.MarkFailed();
                return;
            }
            if (row.Kind == ChatAttachmentKind.Image && !await HasImageSignatureAsync(row))
            {
                row.MarkFailed();
                return;
            }
            row.CompleteUpload(totalChunks, result.Length, result.Sha256, Clock.Now);
            row.ExpiresAt = null;
        });
    }

    [DisableAuditing]
    public virtual async Task<ChatAttachmentDto> GetAsync(Guid id)
    {
        using var unit = _uow.Begin(TransactionScopeOption.RequiresNew);
        var row = await FindOwnedAsync(id);
        var result = ToDto(row);
        await unit.CompleteAsync();
        return result;
    }

    private async Task<ChatAttachment> FindOwnedAsync(Guid id)
    {
        var userId = AbpSession.GetUserId();
        var tenantId = AbpSession.TenantId;
        using (_uow.Current.SetTenantId(tenantId))
        {
            var row = await _attachments.FirstOrDefaultAsync(a => a.SharedAttachmentId == id &&
                a.TenantId == tenantId && a.OwnerUserId == userId);
            if (row == null) throw new UserFriendlyException("Attachment was not found or access was denied.");
            return row;
        }
    }

    private async Task<ChatAttachment> FindParticipantAsync(ChatAttachment owned, UserIdentifier participant)
    {
        using (_uow.Current.SetTenantId(participant.TenantId))
        {
            var row = await _attachments.FirstOrDefaultAsync(a => a.SharedAttachmentId == owned.SharedAttachmentId &&
                a.TenantId == participant.TenantId && a.OwnerUserId == participant.UserId &&
                a.SenderUserId == owned.SenderUserId && a.SenderTenantId == owned.SenderTenantId &&
                a.ReceiverUserId == owned.ReceiverUserId && a.ReceiverTenantId == owned.ReceiverTenantId);
            if (row == null) throw new UserFriendlyException("Attachment metadata is incomplete.");
            return row;
        }
    }

    private async Task<ChatAttachmentDto> ChangeAsync(Guid id, bool senderOnly, Func<ChatAttachment, Task> change)
    {
        if (id == Guid.Empty) throw new UserFriendlyException("Invalid attachment identifier.");
        var gate = Gates[(int)((uint)id.GetHashCode() % (uint)Gates.Length)];
        await gate.WaitAsync();
        try
        {
            ChatAttachmentDto result;
            AttachmentNotification notification = null;
            UserIdentifier notificationSender = null;
            UserIdentifier notificationReceiver = null;
            string deleteKey = null;
            using (var unit = _uow.Begin(TransactionScopeOption.RequiresNew))
            {
                var owned = await FindOwnedAsync(id);
                var sender = Sender(owned);
                var receiver = Receiver(owned);
                var actor = senderOnly ? sender : receiver;
                if (actor.UserId != AbpSession.GetUserId() || actor.TenantId != AbpSession.TenantId)
                    throw new UserFriendlyException("You are not permitted to perform this attachment operation.");

                // The sender row is authoritative; the receiver row is a tenant-local mirror.
                var source = await FindParticipantAsync(owned, sender);
                var mirror = await FindParticipantAsync(owned, receiver);
                await change(source);
                CopyState(source, mirror);
                using (_uow.Current.SetTenantId(source.TenantId))
                    await _attachments.UpdateAsync(source);
                using (_uow.Current.SetTenantId(mirror.TenantId))
                    await _attachments.UpdateAsync(mirror);
                await _uow.Current.SaveChangesAsync();
                result = ToDto(source);
                notification = new AttachmentNotification
                {
                    Id = source.SharedAttachmentId,
                    FileName = source.FileName,
                    Kind = source.Kind,
                    Status = ToDto(source).Status,
                    UploadedBytes = source.UploadedBytes,
                    FileSize = source.FileSize
                };
                notificationSender = sender;
                notificationReceiver = receiver;
                if (source.Status == ChatAttachmentStatus.Cancelled || source.Status == ChatAttachmentStatus.Failed)
                    deleteKey = source.StorageKey;
                await unit.CompleteAsync();
            }
            if (deleteKey != null)
            {
                try { await _storage.DeleteAsync(deleteKey); }
                catch (Exception ex) { Logger.Warn("Attachment storage cleanup failed.", ex); }
            }
            if (notification != null)
            {
                await NotifyAttachmentChangeAsync(notificationSender, notification);
                await NotifyAttachmentChangeAsync(notificationReceiver, notification);
            }
            return result;
        }
        finally { gate.Release(); }
    }

    private async Task NotifyAttachmentChangeAsync(UserIdentifier user, AttachmentNotification notification)
    {
        try
        {
            var clients = await _onlineClients.GetAllByUserIdAsync(user);
            await _communicator.SendAttachmentChangeToClients(clients, notification);
        }
        catch (Exception ex)
        {
            Logger.Warn("Unable to deliver chat attachment state notification.", ex);
        }
    }

    private static UserIdentifier Sender(ChatAttachment row) => new UserIdentifier(row.SenderTenantId, row.SenderUserId);
    private static UserIdentifier Receiver(ChatAttachment row) => new UserIdentifier(row.ReceiverTenantId, row.ReceiverUserId);

    private static void EnsureNotExpired(ChatAttachment row)
    {
        if (row.ExpiresAt.HasValue && row.ExpiresAt.Value <= Clock.Now)
            throw new UserFriendlyException("The attachment transfer has expired.");
    }

    private static void CopyState(ChatAttachment source, ChatAttachment mirror)
    {
        mirror.Status = source.Status;
        mirror.UploadedBytes = source.UploadedBytes;
        mirror.NextChunkIndex = source.NextChunkIndex;
        mirror.TotalChunks = source.TotalChunks;
        mirror.Sha256 = source.Sha256;
        mirror.AcceptedAt = source.AcceptedAt;
        mirror.CompletedAt = source.CompletedAt;
        mirror.ExpiresAt = source.ExpiresAt;
    }

    internal static ChatAttachmentDto ToDto(ChatAttachment row)
    {
        var status = row.Status;
        if (row.ExpiresAt.HasValue && row.ExpiresAt.Value <= Clock.Now &&
            (status == ChatAttachmentStatus.Offered || status == ChatAttachmentStatus.Accepted || status == ChatAttachmentStatus.Uploading))
            status = ChatAttachmentStatus.Expired;
        return new ChatAttachmentDto
        {
            Id = row.SharedAttachmentId,
            FileName = row.FileName,
            ContentType = row.ContentType,
            FileSize = row.FileSize,
            Kind = row.Kind,
            Status = status,
            UploadedBytes = row.UploadedBytes,
            ChunkSize = row.ChunkSize,
            NextChunkIndex = row.NextChunkIndex,
            Sha256 = row.Sha256,
            CreationTime = row.CreationTime,
            ExpiresAt = row.ExpiresAt,
            AcceptedAt = row.AcceptedAt,
            CompletedAt = row.CompletedAt
        };
    }

    private static string NormalizeImageType(string value)
    {
        var type = value?.Trim().ToLowerInvariant();
        if (type == "image/png" || type == "image/jpeg" || type == "image/gif" || type == "image/webp")
            return type;
        throw new UserFriendlyException("Unsupported image type. Use PNG, JPEG, GIF or WebP.");
    }

    private async Task<bool> HasImageSignatureAsync(ChatAttachment row)
    {
        await using var stream = await _storage.OpenReadAsync(row.StorageKey);
        var header = new byte[12];
        if (await stream.ReadAtLeastAsync(header, 12, false) < 12) return false;
        return row.ContentType switch
        {
            "image/png" => header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => header[0] == 255 && header[1] == 216 && header[2] == 255,
            "image/gif" => header.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || header.AsSpan(0, 6).SequenceEqual("GIF89a"u8),
            "image/webp" => header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
    }
}
