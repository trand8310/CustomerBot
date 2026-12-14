import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import { service, state } from '../api';
import { getNotificationSettings, setSubscription, type NotificationSettings } from '../services/notifications';

// Keep in-flight saves alive when switching between settings sections.
export const useAccountSettingsStore = defineStore('accountSettings', () => {
    const user = computed(() => state.session?.user);
    const savingAvatar = ref(false);
    async function changeAvatar(useGravatar: boolean) {
        const current = user.value;
        if (!current || savingAvatar.value) return;
        savingAvatar.value = true;
        try {
            await service('Session', 'ChangeGravatarPreference', { method: 'POST', data: { useGravatar } });
            current.useGravatar = useGravatar;
        } catch {
            // Keep the last confirmed value. The API reports the error.
        } finally {
            savingAvatar.value = false;
        }
    }

    const account = ref<NotificationSettings>();
    const loading = ref(false);
    const pending = ref('');

    async function load() {
        if (loading.value || pending.value) return;
        loading.value = true;
        try {
            account.value = await getNotificationSettings();
        } catch {
            account.value = undefined;
        } finally {
            loading.value = false;
        }
    }

    async function save(enabled: boolean, item?: NotificationSettings['notifications'][number]) {
        if (pending.value || loading.value || !account.value) return;
        pending.value = item?.name ?? 'all';
        try {
            await setSubscription(enabled, item?.name);
            if (item) item.isSubscribed = enabled;
            else account.value.receiveNotifications = enabled;
        } catch {
            // Keep the last confirmed values. The API reports the error.
        } finally {
            pending.value = '';
        }
    }

    return { user, savingAvatar, changeAvatar, account, loading, pending, load, save };
});
