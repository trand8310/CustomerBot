import { useStorage } from '@vueuse/core';
import { defineStore } from 'pinia';
import type { MaybeRefOrGetter } from 'vue';
import { useSessionStore } from './index';

export const pageSizes = [10, 20, 50];
export const popupDurations = [3, 4.5, 10, 0];
export const densities = ['compact', 'standard', 'relaxed'] as const;

export function accountKey(): string {
    const { session } = useSessionStore();
    return JSON.stringify([
        session?.tenant?.id ?? session?.tenant?.tenancyName ?? null,
        session?.user?.id ?? session?.user?.userName,
    ]);
}

export function preferenceKey(name: string): string {
    return `customerbot:preferences:v1:${accountKey()}:${name}`;
}

export function storedChoice<T extends boolean | number | string>(
    key: MaybeRefOrGetter<string>,
    choices: readonly T[],
    fallback: T
) {
    return useStorage<T>(key, fallback, undefined, {
        flush: 'sync',
        writeDefaults: false,
        serializer: {
            read: (raw) => choices.find((value) => String(value) === raw) ?? fallback,
            write: String,
        },
        onError() {
            // Preferences still work in memory when the browser blocks storage.
        },
    });
}

function toggle(name: string, initial = true) {
    return storedChoice<boolean>(() => preferenceKey(name), [true, false], initial);
}

export const usePreferencesStore = defineStore('preferences', () => ({
    desktopSidebarOpen: storedChoice('customerbot:sidebar:desktop-open', [true, false], true),
    mobileSidebarOpen: storedChoice('customerbot:sidebar:mobile-open', [true, false], false),
    startPage: useStorage(() => preferenceKey('startPage'), '', undefined, { writeDefaults: false, flush: 'sync' }),
    quickTheme: toggle('quickTheme'),
    singleMenu: toggle('singleMenu', false),
    stickyHeader: toggle('stickyHeader', false),
    breadcrumbs: toggle('breadcrumbs'),
    showTabs: toggle('showTabs'),
    restoreTabs: toggle('restoreTabs'),
    showFooter: toggle('showFooter'),
    charts: toggle('charts'),
    workflow: toggle('workflow'),
    pageSize: storedChoice(() => preferenceKey('pageSize'), pageSizes, 10),
    rememberListState: toggle('rememberListState'),
    density: storedChoice(() => preferenceKey('density'), densities, 'standard'),
    stripedRows: toggle('stripedRows', false),
    highlightRow: toggle('highlightRow'),
    notifyPopups: toggle('notifyPopups'),
    popupDuration: storedChoice(() => preferenceKey('popupDuration'), popupDurations, 4.5),
    notificationPreview: toggle('notificationPreview'),
    desktopNotifications: toggle('desktopNotifications'),
    inboxBadge: toggle('inboxBadge'),
    chatBadge: toggle('chatBadge'),
    chatShortcut: storedChoice(() => preferenceKey('chatShortcut'), ['enter', 'ctrl-enter'], 'enter'),
    chatImages: toggle('chatImages'),
    chatTime: toggle('chatTime'),
    chatSort: storedChoice(() => preferenceKey('chatSort'), ['unread', 'online', 'name'], 'unread'),
}));
