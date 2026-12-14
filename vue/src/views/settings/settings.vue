<script setup lang="ts">
import { computed, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { t } from '../../api';
import { useLanguageOptions } from '../../composables/language';
import { useAccountSettingsStore } from '../../store/account-settings';
import { useBusinessPreferencesStore } from '../../store/business-preferences';
import { useThemeStore } from '../../store/theme';
import AppearanceSettings from './appearance-settings.vue';
import WorkspaceSettings from './workspace-settings.vue';
import TableSettings from './table-settings.vue';
import BusinessSettings from './business-settings.vue';
import NotificationSettings from './notification-settings.vue';
import ChatSettings from './chat-settings.vue';
import AccountSettings from './account-settings.vue';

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

<style>
.settings {
    container-type: inline-size;
    --spacing: clamp(16px, 1.65vw, 26px);
}
.settings .heading {
    margin: 10px 0 20px;
    flex-wrap: wrap;
    gap: 8px;
}
.settings .save-status,
.settings small {
    color: var(--app-muted);
    font-size: 13px;
    font-weight: 400;
}
.settings .save-status i {
    margin-inline-end: 4px;
    color: var(--app-accent);
}
.settings .settings-sheet {
    padding: 0;
    border-radius: 10px;
}
.settings-nav {
    display: flex;
    gap: 0 clamp(12px, 1.8cqi, 32px);
    padding: 0 var(--spacing);
    border-bottom: 1px solid var(--app-border);
}
.settings-nav a {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: 8px;
    text-align: center;
    min-height: 58px;
    padding: 8px 4px;
    margin-bottom: -1px;
    border-bottom: 3px solid transparent;
    color: var(--app-muted);
    font-weight: 500;
    text-decoration: none;
}
.settings-nav a.selected,
.settings-nav a:hover {
    color: var(--app-accent);
}
.settings-nav a.selected {
    border-color: currentColor;
    font-weight: 650;
}
.settings-content {
    padding: 0 var(--spacing) 12px;
}
.settings-group + .settings-group {
    border-top: 1px solid var(--app-border);
    margin-top: 8px;
}
.settings-group > header,
.settings-group > h2,
.settings .setting {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
}
.settings-group > header,
.settings-group > h2 {
    padding-block: 19px;
    flex-wrap: wrap;
    row-gap: 4px;
}
.settings-group h2 {
    font-size: 16px;
    line-height: 1.5;
    font-weight: 650;
    margin: 0;
}
.settings .setting {
    min-height: 60px;
    padding-block: 13px;
    font-weight: 500;
    border-top: 1px solid var(--app-border);
}
.settings .setting small {
    display: block;
    margin-top: 4px;
}
.settings .setting > :is(.el-select, .el-input-number) {
    flex: 0 0 200px;
    font-weight: 400;
}
.settings .setting > .wide-control {
    width: min(60%, 530px);
    font-weight: 400;
}
@container (max-width: 940px) {
    .settings-nav {
        flex-wrap: wrap;
        gap: 4px;
        padding: 10px;
    }
    .settings-nav a {
        flex: 1 0 23%;
        min-width: 0;
        min-height: 44px;
        border: 0;
        border-radius: 6px;
    }
    .settings-nav a.selected {
        background: var(--el-color-primary-light-9);
    }
    .settings-nav:has(> :last-child:nth-child(6)) a {
        flex-basis: 30%;
    }
}
@container (max-width: 570px) {
    .settings-nav {
        padding: 8px 6px;
    }
    .settings-nav a {
        padding-inline: 1px;
        flex-direction: column;
        font-size: clamp(11px, 3.8cqi, 13px);
        gap: 5px;
        overflow-wrap: anywhere;
    }
    .settings .setting:has(.el-select, .el-input-number, .wide-control) {
        flex-wrap: wrap;
    }
    .settings .setting > :is(.el-select, .el-input-number) {
        flex-basis: 148px;
    }
    .settings .setting > .wide-control {
        width: 100%;
    }
}
</style>
