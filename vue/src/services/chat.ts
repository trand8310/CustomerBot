import {
    HubConnectionBuilder,
    HubConnectionState,
    LogLevel,
    type HubConnection,
} from '@microsoft/signalr';
import { service } from '../api';
import { accessToken, encryptedAccessToken } from '../api/auth';
import { readItem, storageKeys } from '../api/storage';

export interface ChatFriend {
    friendUserId: number;
    friendTenantId: number | null;
    friendUserName: string;
    friendTenancyName?: string | null;
    friendProfilePictureId?: string | null;
    profilePictureContent?: string | null;
    unreadMessageCount: number;
    isOnline: boolean;
    state: number;
}

export interface FriendCandidate {
    userId: number;
    tenantId: number | null;
    userName: string;
    displayName: string;
    tenantName?: string | null;
    profilePictureId?: string | null;
    profilePictureContent?: string | null;
    isOnline: boolean;
}

export interface ChatFriendsResult {
    friends: ChatFriend[];
    currentUserProfilePictureContent?: string | null;
}

export interface ChatMessage {
    id: number;
    userId: number;
    tenantId: number | null;
    targetUserId: number;
    targetTenantId: number | null;
    side: number;
    readState: number;
    receiverReadState: number;
    message: string;
    creationTime: string;
    sharedMessageId: string | null;
}

export type ChatEventName =
    | 'message'
    | 'friendship'
    | 'connection'
    | 'state'
    | 'allRead'
    | 'read'
    | 'deleted'
    | 'connectionState'
    | 'attachment';

export interface ChatEvent {
    name: ChatEventName;
    payload: any;
    extra?: any;
}

export type ChatAttachmentKind = 1 | 2;
export type ChatAttachmentStatus = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9;

export interface ChatAttachment {
    id: string;
    fileName: string;
    contentType: string;
    fileSize: number;
    kind: ChatAttachmentKind;
    status: ChatAttachmentStatus;
    uploadedBytes: number;
    chunkSize: number;
    nextChunkIndex: number;
    sha256?: string | null;
    creationTime: string;
    expiresAt?: string | null;
    acceptedAt?: string | null;
    completedAt?: string | null;
}

export interface ChatAttachmentNotification {
    id: string;
    fileName: string;
    kind: ChatAttachmentKind;
    status: ChatAttachmentStatus;
    uploadedBytes: number;
    fileSize: number;
}

export interface CreateChatAttachmentInput {
    fileName: string;
    contentType: string;
    fileSize: number;
    kind: ChatAttachmentKind;
    userId: number;
    tenantId: number | null;
}

const attachmentApiBase = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:44311').replace(/\/$/, '');

export async function createChatImage(input: CreateChatAttachmentInput): Promise<ChatAttachment> {
    return service('ChatAttachment', 'CreateImage', { method: 'POST', data: input });
}

export async function createChatFileInvitation(input: CreateChatAttachmentInput): Promise<ChatAttachment> {
    return service('ChatAttachment', 'CreateFileInvitation', { method: 'POST', data: input });
}

export async function getChatAttachment(id: string): Promise<ChatAttachment> {
    return service('ChatAttachment', 'Get', { params: { id }, background: true });
}

export async function acceptChatAttachment(id: string): Promise<ChatAttachment> {
    return service('ChatAttachment', 'Accept', { method: 'POST', params: { id } });
}

export async function rejectChatAttachment(id: string): Promise<ChatAttachment> {
    return service('ChatAttachment', 'Reject', { method: 'POST', params: { id } });
}

export async function cancelChatAttachment(id: string): Promise<ChatAttachment> {
    return service('ChatAttachment', 'Cancel', { method: 'POST', params: { id } });
}

function blobToBase64(blob: Blob): Promise<string> {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onerror = () => reject(reader.error || new Error('Unable to read attachment chunk.'));
        reader.onload = () => {
            const value = String(reader.result || '');
            const comma = value.indexOf(',');
            if (comma < 0) reject(new Error('Invalid attachment chunk encoding.'));
            else resolve(value.slice(comma + 1));
        };
        reader.readAsDataURL(blob);
    });
}

export async function uploadChatAttachment(
    file: File,
    attachment: ChatAttachment,
    onProgress?: (uploadedBytes: number, totalBytes: number) => void,
): Promise<ChatAttachment> {
    if (file.size !== attachment.fileSize || file.name !== attachment.fileName)
        throw new Error('所选文件与附件邀请不匹配。');
    if (!attachment.chunkSize || attachment.chunkSize <= 0)
        throw new Error('附件分片配置无效。');

    const totalChunks = Math.ceil(file.size / attachment.chunkSize);
    let nextChunk = Math.max(0, attachment.nextChunkIndex || 0);
    while (nextChunk < totalChunks) {
        const start = nextChunk * attachment.chunkSize;
        const end = Math.min(file.size, start + attachment.chunkSize);
        const contentBase64 = await blobToBase64(file.slice(start, end));
        let attempts = 0;
        while (true) {
            try {
                const result = await service('ChatAttachment', 'UploadChunk', {
                    method: 'POST',
                    data: { attachmentId: attachment.id, chunkIndex: nextChunk, contentBase64 },
                });
                const reportedNextChunk = Number(result?.nextChunkIndex ?? (nextChunk + 1));
                if (!Number.isInteger(reportedNextChunk) || reportedNextChunk <= nextChunk || reportedNextChunk > totalChunks)
                    throw new Error('服务器返回了无效的分片上传进度。');
                nextChunk = reportedNextChunk;
                break;
            } catch (error) {
                // The server may have committed a chunk even when its response was lost.
                // Re-read its authoritative offset before retrying to avoid duplicate chunks.
                let latest: ChatAttachment | null = null;
                try {
                    latest = await getChatAttachment(attachment.id);
                } catch { /* Keep the original upload error. */ }
                if (latest?.status === 9)
                    throw new Error('服务器已将附件标记为上传失败，请重新发送。');
                if (latest && latest.nextChunkIndex > nextChunk) {
                    nextChunk = latest.nextChunkIndex;
                    break;
                }
                attempts++;
                if (attempts >= 3) throw error;
                await new Promise(resolve => window.setTimeout(resolve, 500 * (2 ** (attempts - 1))));
            }
        }
        onProgress?.(Math.min(file.size, nextChunk * attachment.chunkSize), file.size);
    }

    await service('ChatAttachment', 'CompleteUpload', {
        method: 'POST',
        params: { id: attachment.id, totalChunks, expectedSha256: '' },
    });
    return getChatAttachment(attachment.id);
}

export async function downloadChatAttachmentBlob(id: string, inline = false): Promise<Blob> {
    // Use the same Web Storage authentication as the normal API and SignalR.
    const token = accessToken();
    const tenant = readItem(storageKeys.tenantId);
    const headers: Record<string, string> = {};
    if (token) headers.Authorization = `Bearer ${token}`;
    if (tenant) headers['Abp.TenantId'] = tenant;

    const response = await fetch(
        `${attachmentApiBase}/api/chat-attachments/${encodeURIComponent(id)}/download?download=${inline ? 'false' : 'true'}`,
        { method: 'GET', headers, credentials: 'include' },
    );
    if (!response.ok) {
        let message = `附件下载失败（HTTP ${response.status}）`;
        try {
            const body = await response.json();
            message = body?.error?.message || message;
        } catch { /* The server may return a non-JSON error page. */ }
        throw new Error(message);
    }
    return response.blob();
}

export async function downloadChatAttachment(id: string, fileName: string) {
    const blob = await downloadChatAttachmentBlob(id, false);
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName || 'attachment';
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 30000);
}

let connection: HubConnection | undefined;
let starting: Promise<void> | undefined;
const listeners = new Set<(event: ChatEvent) => void>();

function emit(name: ChatEventName, payload?: any, extra?: any) {
    for (const listener of listeners) {
        try {
            listener({ name, payload, extra });
        } catch (error) {
            console.error('Chat event handler failed:', error);
        }
    }
}

export function subscribeChat(listener: (event: ChatEvent) => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
}

export async function startChat() {
    if (connection?.state === HubConnectionState.Connected) return;
    if (starting) return starting;

    // Do not create a second HubConnection while automatic reconnect is running.
    if (connection && connection.state !== HubConnectionState.Disconnected) return;
    if (connection?.state === HubConnectionState.Disconnected) connection = undefined;

    starting = (async () => {
        // Read the encrypted token returned by TokenAuth and stored in Web Storage.
        const encrypted = encryptedAccessToken();
        if (!encrypted) throw new Error('Chat authentication token is missing or expired.');

        const base = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:44311').replace(/\/$/, '');
        const hub = new HubConnectionBuilder()
            .withUrl(`${base}/signalr-chat?enc_auth_token=${encodeURIComponent(encrypted)}`)
            .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
            .configureLogging(LogLevel.Warning)
            .build();

        hub.on('getChatMessage', (message: ChatMessage) => emit('message', message));
        hub.on('getFriendshipRequest', (friend: ChatFriend, isOwnRequest: boolean) =>
            emit('friendship', friend, isOwnRequest)
        );
        hub.on('getUserConnectNotification', (user: any, connected: boolean) =>
            emit('connection', user, connected)
        );
        hub.on('getUserStateChange', (user: any, state: number) => emit('state', user, state));
        hub.on('getallUnreadMessagesOfUserRead', (user: any) => emit('allRead', user));
        hub.on('getReadStateChange', (user: any) => emit('read', user));
        hub.on('getUserDeleted', (user: any) => emit('deleted', user));
        hub.on('getChatAttachmentChange', (attachment: ChatAttachmentNotification) => emit('attachment', attachment));
        hub.onreconnecting(() => emit('connectionState', 'reconnecting'));
        hub.onreconnected(async () => {
            try {
                await hub.invoke('Register');
            } catch (error) {
                console.warn('Chat hub registration failed:', error);
            }
            emit('connectionState', 'connected');
        });
        hub.onclose(() => {
            if (connection === hub) connection = undefined;
            emit('connectionState', 'disconnected');
        });

        connection = hub;
        try {
            await hub.start();
            await hub.invoke('Register');
            emit('connectionState', 'connected');
        } catch (error) {
            if (connection === hub) connection = undefined;
            await hub.stop().catch(() => {});
            throw error;
        }
    })();

    try {
        await starting;
    } finally {
        starting = undefined;
    }
}

export async function stopChat() {
    const hub = connection;
    connection = undefined;
    if (hub) await hub.stop();
}

export async function getChatFriends(): Promise<ChatFriendsResult> {
    const result = await service('Chat', 'GetUserChatFriendsWithSettings', { background: true });
    return {
        friends: result?.friends ?? [],
        currentUserProfilePictureContent: result?.currentUserProfilePictureContent ?? null,
    };
}

export async function findNonFriends(
    filter = '',
    skipCount = 0,
    maxResultCount = 20
): Promise<{ items: FriendCandidate[]; totalCount: number }> {
    // Keep this request visible so ABP authorization/feature errors are not hidden.
    const result = await service('Friendship', 'FindNonFriends', {
        method: 'POST',
        data: { filter, skipCount, maxResultCount },
    });
    return { items: result?.items ?? [], totalCount: result?.totalCount ?? 0 };
}

export async function createFriendshipRequest(tenantId: number | null, userId: number): Promise<ChatFriend> {
    return await service('Friendship', 'CreateFriendshipRequest', {
        method: 'POST',
        data: { tenantId, userId },
    });
}

export async function acceptFriendshipRequest(tenantId: number | null, userId: number): Promise<void> {
    await service('Friendship', 'AcceptFriendshipRequest', { method: 'POST', data: { tenantId, userId } });
}

export async function rejectFriendshipRequest(tenantId: number | null, userId: number): Promise<void> {
    await service('Friendship', 'RejectFriendshipRequest', { method: 'POST', data: { tenantId, userId } });
}

export async function cancelFriendshipRequest(tenantId: number | null, userId: number): Promise<void> {
    await service('Friendship', 'CancelFriendshipRequest', { method: 'POST', data: { tenantId, userId } });
}

export async function removeFriend(tenantId: number | null, userId: number): Promise<void> {
    await service('Friendship', 'RemoveFriend', { method: 'DELETE', params: { TenantId: tenantId, UserId: userId } });
}

export async function getChatMessages(
    tenantId: number | null,
    userId: number,
    maxResultCount = 50,
    minMessageId?: number
): Promise<ChatMessage[]> {
    const result = await service('Chat', 'GetUserChatMessages', {
        background: true,
        params: {
            TenantId: tenantId,
            UserId: userId,
            MaxResultCount: maxResultCount,
            MinMessageId: minMessageId,
        },
    });
    return result?.items ?? [];
}

export async function markChatMessagesRead(tenantId: number | null, userId: number) {
    await service('Chat', 'MarkAllUnreadMessagesOfUserAsRead', {
        method: 'POST',
        data: { tenantId, userId },
        background: true,
    });
}

export async function sendChatMessage(tenantId: number | null, userId: number, message: string) {
    if (!connection || connection.state !== HubConnectionState.Connected) {
        throw new Error('Chat connection is not available.');
    }

    const error = await connection.invoke<string>('SendMessage', {
        tenantId,
        userId,
        message,
    });
    if (error) throw new Error(error);
}
