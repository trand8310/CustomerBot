<script setup lang="ts">
import { computed, watch, ref } from 'vue';
import { useFullscreen } from '@vueuse/core';
import { useRouter } from 'vue-router';
import dayjs from 'dayjs';
import { state, t } from '../../api';
import { useLanguageOptions } from '../../composables/language';
import { themes, useThemeStore } from '../../store/theme';
import { useNotificationsStore } from '../../store/notifications';
import { usePreferencesStore } from '../../store/preferences';
import { markAllNotificationsRead, markNotificationRead, refreshNotifications } from '../../services/notifications';

defineEmits<{ logout: [] }>();
const router = useRouter();
const { isFullscreen, isSupported, toggle } = useFullscreen();
const notifications = useNotificationsStore();
const preferences = usePreferencesStore();
const inboxOpen = ref(false);
const theme = useThemeStore();
const { languages, currentLanguage, changingLanguage, selectLanguage } = useLanguageOptions();
const saving = computed(() => changingLanguage.value || !!theme.pending);
const languageLabel = computed(() =>
    currentLanguage.value ? `${t('Language', '语言')} · ${currentLanguage.value.displayName}` : t('Language', '语言')
);
watch(inboxOpen, (open) => {
    if (open) void refreshNotifications().catch(() => {});
});
async function openNotice(item: { id: string; path: string | null; read: boolean }) {
    if (!item.read) await markNotificationRead(item.id);
    inboxOpen.value = false;
    if (item.path?.startsWith('/app/')) await router.push(item.path);
}
</script>
<template>
    <div class="topbar-actions">
        <button
            v-if="isSupported"
            type="button"
            class="tool"
            :title="isFullscreen ? t('ExitFullscreen', '退出全屏') : t('Fullscreen', '全屏')"
            :aria-pressed="isFullscreen"
            @click="toggle()">
            <i :class="['fa-solid', isFullscreen ? 'fa-compress' : 'fa-expand']" aria-hidden="true"></i>
        </button>
        <el-dropdown v-if="preferences.quickTheme" trigger="click" :disabled="saving" @command="theme.select">
            <button type="button" class="tool" :title="t('SwitchTheme')" :aria-label="t('SwitchTheme')">
                <i class="fa-solid fa-palette" aria-hidden="true"></i>
            </button>
            <template #dropdown>
                <el-dropdown-menu class="theme-menu">
                    <el-dropdown-item
                        v-for="option in themes"
                        :key="option.id"
                        :command="option.id"
                        :aria-current="theme.current === option.id ? 'true' : undefined">
                        <span class="theme-swatch" :data-theme="option.id" aria-hidden="true"></span>
                        {{ t(option.label) }}
                        <i v-if="theme.current === option.id" class="fa-solid fa-check" aria-hidden="true"></i>
                    </el-dropdown-item>
                </el-dropdown-menu>
            </template>
        </el-dropdown>
        <el-dropdown v-if="languages.length" trigger="click" :disabled="saving" @command="selectLanguage">
            <button type="button" class="tool" :aria-label="languageLabel" :title="languageLabel">
                <img v-if="currentLanguage?.flag" :src="currentLanguage.flag" class="language-flag" alt="" />
                <i v-else class="fa-solid fa-globe" aria-hidden="true"></i>
            </button>
            <template #dropdown>
                <el-dropdown-menu class="language-menu">
                    <el-dropdown-item
                        v-for="language in languages"
                        :key="language.name"
                        :command="language.name"
                        :disabled="language.name === currentLanguage?.name"
                        :aria-current="language.name === currentLanguage?.name ? 'true' : undefined">
                        <img v-if="language.flag" :src="language.flag" class="language-flag" alt="" />
                        <i v-else class="fa-solid fa-globe language-fallback" aria-hidden="true"></i>
                        <span :lang="language.locale" dir="auto">{{ language.displayName }}</span>
                    </el-dropdown-item>
                </el-dropdown-menu>
            </template>
        </el-dropdown>
        <el-popover
            v-model:visible="inboxOpen"
            trigger="click"
            placement="bottom-end"
            :width="380"
            :title="t('Notifications', '通知')">
            <template #reference>
                <button
                    type="button"
                    class="tool"
                    :aria-label="
                        t('Notifications', '通知') + (preferences.inboxBadge && notifications.unread ? ' (' + notifications.unread + ')' : '')
                    "
                    :title="t('Notifications', '通知')">
                    <i class="fa-regular fa-bell" aria-hidden="true"></i>
                    <span v-if="preferences.inboxBadge && notifications.unread" class="unread">
                        {{ notifications.unread > 99 ? '99+' : notifications.unread }}
                    </span>
                </button>
            </template>
            <div v-if="notifications.unread" class="inbox-actions">
                <el-button link type="primary" @click="markAllNotificationsRead">{{ t('MarkAllAsRead', 'Mark all as read') }}</el-button>
            </div>
            <ul v-if="notifications.recent.length" class="inbox">
                <li v-for="item in notifications.recent" :key="item.id">
                    <button
                        type="button"
                        class="notice"
                        :class="{ 'notice-unread': !item.read }"
                        @click="openNotice(item)">
                        <span>{{ item.message }}</span>
                        <time>{{ dayjs(item.received).format('MM-DD HH:mm') }}</time>
                    </button>
                </li>
            </ul>
            <span v-else>{{ t('NoNotifications', '暂无通知') }}</span>
        </el-popover>
        <el-dropdown trigger="click" placement="bottom-end">
            <button type="button" class="account" :aria-label="t('Account', '账户')">
                <span class="avatar"><i class="fa-solid fa-user" aria-hidden="true"></i></span>
                <span class="account-name">{{ state.session?.user?.name || state.session?.user?.userName }}</span>
            </button>
            <template #dropdown>
                <el-dropdown-menu class="account-menu">
                    <li class="account-profile">
                        <span class="profile-avatar"><i class="fa-solid fa-user" aria-hidden="true"></i></span>
                        <span class="profile-details">
                            <strong>{{ state.session?.user?.name || state.session?.user?.userName }}</strong>
                            <small>{{ state.session?.tenant?.tenancyName || state.session?.user?.userName }}</small>
                        </span>
                    </li>
                    <li v-if="state.supplierAccess" class="supplier-identity">
                        <strong>{{ state.supplierAccess.supplierName }}</strong>
                        <span>{{ state.supplierAccess.isManager ? t('PrimaryAccount', 'Primary account') : t('SubAccount', 'Sub-account') }}</span>
                        <span v-if="!state.supplierAccess.isManager && state.supplierAccess.primaryUserName">
                            {{ t('PrimaryAccount', 'Primary account') }} {{ state.supplierAccess.primaryUserName }}
                        </span>
                    </li>
                    <el-dropdown-item v-if="router.hasRoute('settings')" @click="router.push({ name: 'settings' })">
                        <i class="fa-solid fa-user-gear" aria-hidden="true"></i>
                        {{ t('PersonalSettings') }}
                    </el-dropdown-item>
                    <el-dropdown-item
                        v-if="router.hasRoute('update-password')"
                        @click="router.push({ name: 'update-password' })">
                        <i class="fa-solid fa-key" aria-hidden="true"></i>
                        {{ t('UpdatePassword', '修改密码') }}
                    </el-dropdown-item>
                    <el-dropdown-item @click="$emit('logout')">
                        <i class="fa-solid fa-right-from-bracket" aria-hidden="true"></i>
                        {{ t('Logout', '退出登录') }}
                    </el-dropdown-item>
                </el-dropdown-menu>
            </template>
        </el-dropdown>
    </div>
</template>
<style scoped>
.topbar-actions,
.account,
.tool,
.avatar {
    display: inline-flex;
    align-items: center;
    justify-content: center;
}
.topbar-actions {
    flex: none;
    gap: 4px;
}
.tool,
.account {
    position: relative;
    cursor: pointer;
    background: transparent;
    color: var(--app-text);
    border: 0;
    border-radius: 6px;
    font: inherit;
}
.tool {
    width: 32px;
    height: 32px;
    font-size: 15px;
}
.theme-menu :deep(.el-dropdown-menu__item) {
    gap: 10px;
    min-width: 156px;
    min-height: 38px;
}
.theme-menu [aria-current] {
    color: var(--app-accent);
    font-weight: 600;
}
.theme-swatch {
    width: 18px;
    height: 18px;
    border-radius: 5px;
    background: linear-gradient(115deg, var(--app-sidebar) 45%, var(--app-brand) 46%);
}
.theme-menu .fa-check {
    margin-inline: auto 0;
}
.language-flag,
.language-fallback {
    flex: none;
    inline-size: 20px;
}
.language-flag {
    display: block;
    border-radius: 2px;
    box-shadow: 0 0 0 1px #183b641c;
}
.language-menu :deep(.el-dropdown-menu__item) {
    gap: 8px;
}
.language-menu .language-fallback {
    margin: 0;
    text-align: center;
}
.tool:hover,
.account:hover {
    background: var(--app-canvas);
    color: var(--app-accent);
}
.account {
    gap: 7px;
    min-height: 36px;
    padding: 3px 5px;
}
.avatar {
    width: 28px;
    height: 28px;
    border-radius: 50%;
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
}
.account-menu {
    width: max-content;
    min-width: min(225px, calc(100vw - 24px));
    max-width: calc(100vw - 24px);
    box-sizing: border-box;
    padding: 8px;
}
.account-profile {
    display: flex;
    align-items: center;
    gap: 12px;
    min-height: 64px;
    padding: 10px 12px;
    margin-bottom: 6px;
    border-bottom: 1px solid var(--app-border);
}
.profile-avatar {
    display: inline-flex;
    flex: 0 0 40px;
    width: 40px;
    height: 40px;
    align-items: center;
    justify-content: center;
    border-radius: 50%;
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
    font-size: 17px;
}
.profile-details {
    display: grid;
    min-width: 0;
    gap: 3px;
}
.profile-details strong,
.profile-details small {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.profile-details strong {
    font-size: 14px;
    font-weight: 600;
}
.profile-details small {
    color: var(--app-muted);
    font-size: 12px;
}
.account-menu :deep(.el-dropdown-menu__item) {
    min-height: 38px;
    padding-inline: 12px;
    border-radius: 6px;
}
.account-menu .fa-solid:not(.fa-user) {
    width: 16px;
    margin-inline-end: 10px;
    text-align: center;
}
.supplier-identity {
    display: grid;
    gap: 8px;
    padding: 12px 12px 14px;
    margin-bottom: 6px;
    overflow-wrap: anywhere;
    color: var(--app-muted);
    border-bottom: 1px solid var(--app-border);
    font-size: 13px;
    line-height: 1.4;
}
.supplier-identity strong {
    color: var(--app-text);
    font-size: 15px;
}
.account-name {
    max-width: 12ch;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.unread {
    position: absolute;
    top: -2px;
    right: -4px;
    min-width: 16px;
    padding: 0 3px;
    border: 1px solid white;
    border-radius: 12px;
    background: #d64250;
    color: white;
    font: 600 10px/15px var(--app-font-family);
}
.inbox {
    list-style: none;
    padding: 0;
    margin: 0;
    max-height: 300px;
    overflow: auto;
}
.inbox li {
    padding: 8px 0;
    overflow-wrap: anywhere;
    border-bottom: 1px solid var(--app-border);
}
.inbox time {
    display: block;
    color: var(--app-muted);
    font-size: 11px;
}
.inbox-actions {
    display: flex;
    justify-content: flex-end;
    padding-bottom: 6px;
}
.notice {
    display: grid;
    width: 100%;
    gap: 5px;
    padding: 2px 0;
    border: 0;
    background: transparent;
    color: var(--app-text);
    text-align: left;
    cursor: pointer;
    font: inherit;
}
.notice:hover {
    color: var(--app-accent);
}
.notice-unread {
    font-weight: 600;
}
@media (max-width: 700px) {
    .account-name {
        display: none;
    }
    .topbar-actions {
        gap: 2px;
    }
    .account {
        min-height: 34px;
        padding: 2px;
    }
}
</style>
