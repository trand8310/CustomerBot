<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useEventListener } from '@vueuse/core';
import { state, t } from '../../api';
import { storeToRefs } from 'pinia';
import { useAccountSettingsStore } from '../../store/account-settings';
import { subscriptionTitle, type NotificationSettings } from '../../services/notifications';
import { popupDurations, usePreferencesStore } from '../../store/preferences';
import SettingSwitch from './setting-switch.vue';

const preferences = usePreferencesStore();
const settings = useAccountSettingsStore();
const { account, loading, pending } = storeToRefs(settings);
const { load, save } = settings;
// Recheck subscription visibility if the session's effective permissions change.
watch(() => JSON.stringify(state.config?.auth?.grantedPermissions), load, { immediate: true });
function title(item: NotificationSettings['notifications'][number]) {
    return subscriptionTitle(item.name, item.displayName);
}

const supportsDesktop =
    window.isSecureContext && 'Notification' in window && typeof Notification.requestPermission === 'function';
const permission = ref(supportsDesktop ? Notification.permission : 'unavailable');
const requesting = ref(false);
const desktopEnabled = computed(() => permission.value === 'granted' && preferences.desktopNotifications);
const desktopHint = computed(() => {
    if (permission.value === 'unavailable') return t('DesktopUnavailable');
    if (permission.value === 'denied') return t('DesktopBlocked');
    if (permission.value === 'default') return t('DesktopPermissionHint');
    return '';
});
useEventListener(window, 'focus', () => {
    if (supportsDesktop) permission.value = Notification.permission;
});
async function toggleDesktop(enabled: boolean) {
    if (!supportsDesktop || requesting.value) return;
    if (enabled && permission.value === 'default') {
        requesting.value = true;
        try {
            permission.value = await Notification.requestPermission();
        } catch {
            permission.value = 'unavailable';
        } finally {
            requesting.value = false;
        }
    }
    preferences.desktopNotifications = enabled && permission.value === 'granted';
}
</script>

<template>
    <section class="settings-group" v-loading="loading" :aria-busy="loading">
        <h2>{{ t('Subscriptions') }}</h2>
        <template v-if="account">
            <div class="setting">
                <span>{{ t('ReceiveNotifications') }}</span>
                <el-switch
                    :model-value="account.receiveNotifications"
                    :aria-label="t('ReceiveNotifications')"
                    :loading="pending === 'all'"
                    :disabled="!!pending"
                    @change="save(Boolean($event))" />
            </div>
            <div v-for="item in account.notifications" :key="item.name" class="setting subscription">
                <div>
                    {{ title(item) }}
                    <small v-if="item.description">{{ item.description }}</small>
                </div>
                <el-switch
                    :model-value="item.isSubscribed"
                    :aria-label="title(item)"
                    :loading="pending === item.name"
                    :disabled="!!pending || !account.receiveNotifications"
                    @change="save(Boolean($event), item)" />
            </div>
        </template>
        <div v-else-if="!loading" class="setting" role="alert">
            {{ t('NotificationSettingsError') }}
            <el-button @click="load">{{ t('RetrySettings') }}</el-button>
        </div>
    </section>
    <section class="settings-group">
        <h2>{{ t('DeviceAlerts') }}</h2>
        <SettingSwitch v-model="preferences.inboxBadge" label="InboxBadge" />
        <SettingSwitch v-model="preferences.notifyPopups" label="PopupNotifications" hint="PopupNotificationsHint" />
        <div class="setting">
            <span>{{ t('NotificationDuration') }}</span>
            <el-select
                v-model="preferences.popupDuration"
                :aria-label="t('NotificationDuration')"
                :disabled="!preferences.notifyPopups">
                <el-option
                    v-for="duration in popupDurations"
                    :key="duration"
                    :value="duration"
                    :label="duration ? t('SecondsValue', undefined, duration) : t('UntilDismissed')" />
            </el-select>
        </div>
        <div class="setting">
            <div>
                {{ t('DesktopNotifications') }}
                <small v-if="desktopHint">{{ desktopHint }}</small>
            </div>
            <el-switch
                :aria-label="t('DesktopNotifications')"
                :model-value="desktopEnabled"
                :loading="requesting"
                :disabled="permission === 'denied' || permission === 'unavailable'"
                @change="toggleDesktop(Boolean($event))" />
        </div>
        <SettingSwitch
            v-model="preferences.notificationPreview"
            label="AlertPreview"
            :disabled="!preferences.notifyPopups && !desktopEnabled" />
    </section>
</template>

<style scoped>
.subscription {
    padding-inline-start: 24px;
}
</style>
