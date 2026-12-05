import {
    HubConnectionBuilder,
    HubConnectionState,
    LogLevel,
    type HubConnection,
} from '@microsoft/signalr';
import { service } from '../api';
import { encryptedAccessToken } from '../api/auth';

export interface ChatFriend {
    friendUserId: number;
    friendTenantId: number | null;
    friendUserName: string;
    friendTenancyName?: string | null;
    friendProfilePictureId?: string | null;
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
    isOnline: boolean;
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
    | 'connectionState';

export interface ChatEvent {
    name: ChatEventName;
    payload: any;
    extra?: any;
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

export async function getChatFriends(): Promise<ChatFriend[]> {
    const result = await service('Chat', 'GetUserChatFriendsWithSettings', { background: true });
    return result?.friends ?? [];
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
