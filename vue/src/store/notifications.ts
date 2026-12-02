import { defineStore } from 'pinia';

export const useNotificationsStore = defineStore('notifications', {
    state: () => ({
        recent: [] as { id: string; message: string; received: string; path: string | null; read: boolean }[],
        unread: 0,
    }),
    actions: {
        setInbox(inbox: {
            unread: number;
            items: { id: string; message: string; at: string; path: string | null; state: string }[];
        }) {
            this.recent = inbox.items.map((item) => ({
                id: item.id,
                message: item.message,
                received: item.at,
                path: item.path,
                read: item.state === 'Read',
            }));
            this.unread = inbox.unread;
        },
    },
});
