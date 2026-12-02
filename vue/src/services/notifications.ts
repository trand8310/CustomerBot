import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { ElNotification } from 'element-plus';
import { cookie, service } from '../api';
import { useNotificationsStore } from '../store/notifications';
import { pinia } from '../store';

let connection: HubConnection | undefined;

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
        data?: {
            message?: string;
            properties?: { Message?: string };
        };
    };
}

export async function startNotifications() {
    await refreshNotifications().catch(() => {});
    if (connection) return;
    const base = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:44311').replace(/\/$/, '');
    const encrypted = cookie('enc_auth_token');
    connection = new HubConnectionBuilder()
        .withUrl(`${base}/signalr?enc_auth_token=${encrypted}`)
        .withAutomaticReconnect()
        .configureLogging(LogLevel.Warning)
        .build();
    connection.on('getNotification', (notification: HostNotification) => {
        const data = notification?.notification?.data;
        const message = data?.properties?.Message || data?.message;
        if (!message) return;
        void refreshNotifications().catch(() => {});
        ElNotification({ title: 'CustomerBot', message });
        if (typeof Notification !== 'undefined' && Notification.permission === 'granted')
            new Notification('CustomerBot', { body: message });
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
