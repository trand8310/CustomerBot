<script setup lang="ts">
import { computed, defineAsyncComponent, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { t } from '../../api';
import { useLanguageOptions } from '../../composables/language';
import { useAccountSettingsStore } from '../../store/account-settings';
import { useBusinessPreferencesStore } from '../../store/business-preferences';
import { useThemeStore } from '../../store/theme';
import AppearanceSettings from './appearance-settings.vue';
import WorkspaceSettings from './workspace-settings.vue';
import BusinessSettings from './business-settings.vue';
import NotificationSettings from './notification-settings.vue';
import ChatSettings from './chat-settings.vue';
import AccountSettings from './account-settings.vue';

const TableSettings = defineAsyncComponent(() => import('./table-settings.vue'));
const route = useRoute();
const router = useRouter();
const theme = useThemeStore();
const account = useAccountSettingsStore();
const business = useBusinessPreferencesStore();
const { changingLanguage } = useLanguageOptions();
const sections = computed(() =>
    [
        { id: 'appearance', title: 'AppearanceAndLanguage', icon: 'fa-palette', component: AppearanceSettings },
        { id: 'workspace', title: 'WorkspacePreferences', icon: 'fa-desktop', component: WorkspaceSettings },
        { id: 'tables', title: 'TablePreferences', icon: 'fa-table-list', component: TableSettings },
        { id: 'business', title: 'BusinessDefaults', icon: 'fa-clipboard-list', component: BusinessSettings },
        { id: 'notifications', title: 'Notifications', icon: 'fa-bell', component: NotificationSettings },
        { id: 'chat', title: 'ChatPreferences', icon: 'fa-comments', component: ChatSettings },
        { id: 'account', title: 'AccountSecurity', icon: 'fa-user-shield', component: AccountSettings },
    ].filter((section) => section.id !== 'business' || business.available)
);
const active = computed(() => sections.value.find((s) => s.id === route.query.section) ?? sections.value[0]);
const saving = computed(() => changingLanguage.value || !!theme.pending || !!account.pending || account.savingAvatar);

function target(id: string) {
    return { name: 'settings', query: { ...route.query, section: id === 'appearance' ? undefined : id } };
}
watch(
    [() => route.fullPath, sections],
    () => {
        if (route.name === 'settings' && route.query.section !== undefined && active.value.id !== route.query.section) {
            void router.replace(target('appearance'));
        }
    },
    { immediate: true }
);
</script>

<template>
    <div class="settings">
        <header class="heading">
            <h1>{{ t('PersonalSettings') }}</h1>
            <span v-if="active.id !== 'account' || saving" class="save-status" role="status">
                <i
                    :class="saving ? 'fa-solid fa-spinner fa-spin' : 'fa-regular fa-circle-check'"
                    aria-hidden="true"></i>
                {{ t(saving ? 'SavingPreferences' : 'SettingsAutoSave') }}
            </span>
        </header>
        <div class="settings-sheet panel">
            <nav class="settings-nav" :aria-label="t('SettingsNavigation')">
                <router-link
                    v-for="section in sections"
                    :key="section.id"
                    :to="target(section.id)"
                    :id="'settings-link-' + section.id"
                    :class="{ selected: active.id === section.id }"
                    :aria-current="active.id === section.id ? 'page' : 'false'">
                    <i class="fa-solid" :class="section.icon" aria-hidden="true"></i>
                    {{ t(section.title) }}
                </router-link>
            </nav>
            <div class="settings-content" role="region" :aria-labelledby="'settings-link-' + active.id">
                <component :is="active.component" />
            </div>
        </div>
    </div>
</template>

<style src="./settings.css"></style>
