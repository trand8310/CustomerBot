import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { ElNotification } from 'element-plus';
import { cookie, service, t } from '../api';
import { encryptedAccessToken, tokenStatus } from '../api/auth';
import { z } from 'zod';
import { useNotificationsStore } from '../store/notifications';
import { usePreferencesStore } from '../store/preferences';
import { pinia } from '../store';

let connection: HubConnection | undefined;

const subscriptionSchema = z.object({
    name: z.string().min(1),
    displayName: z.string().nullish(),
    description: z.string().nullish(),
    isSubscribed: z.boolean(),
});
const settingsSchema = z.object({
    receiveNotifications: z.boolean(),
    notifications: z.array(subscriptionSchema),
});
export type NotificationSettings = z.infer<typeof settingsSchema>;

export function subscriptionTitle(name: string, fallback?: string | null) {
    if (name === 'App.NewUserRegistered') return t('NewUserNotice');
    if (name === 'App.NewTenantRegistered') return t('NewTenantNotice');
    return fallback || name;
}

export async function getNotificationSettings() {
    return settingsSchema.parse(await service('NotificationPreferences', 'GetSettings', { background: true }));
}

export function setSubscription(enabled: boolean, name?: string) {
    const data = name ? { notifications: [{ name, isSubscribed: enabled }] } : { receiveNotifications: enabled };
    return service('NotificationPreferences', 'SaveSettings', { method: 'POST', data });
}

export async function refreshNotifications() {
    const inbox = await service('ProcurementInbox', 'GetRecent', { background: true });
    useNotificationsStore(pinia).setInbox(inbox);
}

export async function markNotificationRead(id: string) {
    await service('ProcurementInbox', 'MarkRead', { method: 'POST', params: { id } });
    await refreshNotifications();
}

export async function markAllNotificationsRead() {
    await service('ProcurementInbox', 'MarkAllRead', { method: 'POST' });
    await refreshNotifications();
}

interface HostNotification {
    notification?: {
        notificationName?: string;
        data?: {
            message?: unknown;
            properties?: { Message?: string };
        };
    };
}

export async function startNotifications() {
    await refreshNotifications().catch(() => {});
    if (connection) return;
    const base = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:44311').replace(/\/$/, '');
    // A tab can use a different session from the most recently written cookie.
    const encrypted = tokenStatus() === 'none' ? cookie('enc_auth_token') : encodeURIComponent(encryptedAccessToken());
    if (!encrypted) return;
    connection = new HubConnectionBuilder()
        .withUrl(`${base}/signalr?enc_auth_token=${encrypted}`)
        .withAutomaticReconnect()
        .configureLogging(LogLevel.Warning)
        .build();
    connection.on('getNotification', (notification: HostNotification) => {
        const data = notification?.notification?.data;
        const message = data?.properties?.Message || data?.message;
        const text =
            typeof message === 'string'
                ? message
                : subscriptionTitle(notification?.notification?.notificationName || '', t('NewMessageAlert'));
        void refreshNotifications().catch(() => {});
        const preferences = usePreferencesStore(pinia);
        const body = preferences.notificationPreview ? text : t('NewMessageAlert');
        if (preferences.notifyPopups)
            ElNotification({ title: 'CustomerBot', message: body, duration: preferences.popupDuration * 1000 });
        if (
            preferences.desktopNotifications &&
            typeof Notification !== 'undefined' &&
            Notification.permission === 'granted'
        ) {
            try {
                new Notification('CustomerBot', { body });
            } catch {
                // Some mobile browsers expose Notification but require a service worker.
            }
        }
    });
    connection.onreconnected(() => connection?.invoke('register').catch(() => {}));
    try {
        await connection.start();
        await connection.invoke('register');
    } catch (error) {
        console.warn('SignalR connection unavailable:', error.message);
        connection = undefined;
    }
}
