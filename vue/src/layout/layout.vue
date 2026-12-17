<script setup lang="ts">
import { computed, onMounted, onScopeDispose, watch, watchSyncEffect } from 'vue';
import { useMediaQuery } from '@vueuse/core';
import '@fortawesome/fontawesome-free/css/fontawesome.min.css';
import '@fortawesome/fontawesome-free/css/solid.min.css';
import '@fortawesome/fontawesome-free/css/regular.min.css';
import 'element-plus/es/components/message-box/style/css';
import { startNotifications } from '../services/notifications';
import { useRoute, useRouter } from 'vue-router';
import WorkspaceTabs from '../components/workspace-tabs/workspace-tabs.vue';
import { useWorkspaceTabs } from '../store/workspace-tabs';
import { accountKey, usePreferencesStore } from '../store/preferences';
import { useThemeStore } from '../store/theme';
import dayjs from 'dayjs';
import { state, permitted, logout, t } from '../api';
import { usePermissionSync } from '../composables/permission-sync';
import TopbarActions from '../components/topbar-actions/topbar-actions.vue';
import ChatWidget from '../components/chat-widget/chat-widget.vue';
import NavigationBreadcrumb from '../components/navigation-breadcrumb/navigation-breadcrumb.vue';
import NavigationMenuItem from '../components/navigation-menu/navigation-menu-item.vue';
import { useNavigationStore } from '../store/navigation';

const route = useRoute(),
    router = useRouter();

usePermissionSync();
onMounted(() => void startNotifications());
const theme = useThemeStore();
const root = document.documentElement;
watchSyncEffect(() => {
    const dark = theme.current === 'black';
    root.dataset.theme = theme.current;
    root.classList.toggle('dark', dark);
});
onScopeDispose(() => {
    delete root.dataset.theme;
    root.classList.remove('dark');
});
const workspace = useWorkspaceTabs();
const navigation = useNavigationStore();
const pages = computed(
    () =>
        new Map(
            navigation.pages
                .filter((page) => {
                    const permission = router.resolve({ name: page.page }).meta.permission;
                    return !permission || permitted(String(permission));
                })
                .map((page) => [page.page, page])
        )
);

const preferences = usePreferencesStore();
const storageKey = 'customerbot:workspace:v1:' + accountKey();
workspace.visit('home', router.resolve({ name: 'home' }).fullPath);
if (preferences.restoreTabs) {
    workspace.restore(
        storageKey,
        (tab) =>
            pages.value.has(tab.name) && tab.fullPath.startsWith('/') && router.resolve(tab.fullPath).name === tab.name
    );
}
function saveWorkspace(enabled: boolean) {
    try {
        if (enabled) {
            const tabs = preferences.rememberListState
                ? workspace.tabs
                : workspace.tabs.map(({ name, fullPath }) => ({ name, fullPath }));
            sessionStorage.setItem(storageKey, JSON.stringify(tabs));
        } else sessionStorage.removeItem(storageKey);
    } catch {
        // Keep the live workspace usable when browser storage is full or disabled.
    }
}
const stopSaving = watchSyncEffect(() => saveWorkspace(preferences.restoreTabs));
onScopeDispose(() => {
    stopSaving();
    workspace.$reset();
});
function logoutWorkspace() {
    stopSaving();
    saveWorkspace(false);
    logout();
}

watch(
    [pages, () => route.fullPath],
    () => {
        for (const tab of workspace.tabs) {
            if (!pages.value.has(tab.name)) workspace.close(tab.name);
        }
        const name = String(route.name);
        if (pages.value.has(name)) workspace.visit(name, route.fullPath);
        else if (route.meta.permission && !permitted(String(route.meta.permission)))
            void router.replace({ name: 'home' });
    },
    { immediate: true }
);

const topbarPages = computed(() =>
    navigation.pages.filter((page) => {
        if (page.page === 'home' || !page.topbar || page.menu === false) return false;
        const permission = router.resolve({ name: page.page }).meta.permission;
        return !permission || permitted(String(permission));
    })
);

const mobile = useMediaQuery('(max-width: 700px)');
const sidebarOpen = computed({
    get: () => (mobile.value ? preferences.mobileSidebarOpen : preferences.desktopSidebarOpen),
    set: (open: boolean) => {
        if (mobile.value) preferences.mobileSidebarOpen = open;
        else preferences.desktopSidebarOpen = open;
    },
});

watch(
    () => route.path,
    () => {
        if (mobile.value) preferences.mobileSidebarOpen = false;
    }
);
</script>
<template>
    <div
        v-if="state.session?.user"
        class="customerbot-layout"
        :data-density="preferences.density"
        :class="{
            collapsed: !sidebarOpen,
            'header-fixed': preferences.stickyHeader,
            'tabs-hidden': !preferences.showTabs,
            'striped-rows': preferences.stripedRows,
            'no-row-highlight': !preferences.highlightRow,
        }">
        <button
            v-if="sidebarOpen"
            class="sidebar-backdrop"
            aria-label="Close sidebar"
            @click="sidebarOpen = false"></button>
        <aside class="app-sidebar">
            <div class="sidebar-brand">
                <router-link
                    class="brand-link"
                    :aria-label="t('QuotationManagementSystem', '报价管理系统')"
                    :to="{ name: router.hasRoute('home') ? 'home' : 'app' }">
                    <i class="fa-solid fa-industry" aria-hidden="true"></i>
                    <span class="brand-text">{{ t('QuotationManagementSystem', '报价管理系统') }}</span>
                </router-link>
            </div>
            <div class="sidebar-wrapper">
                <el-menu
                    router
                    :key="String(preferences.singleMenu)"
                    :unique-opened="preferences.singleMenu"
                    popper-class="sidebar-menu-popper"
                    :collapse="!mobile && !sidebarOpen"
                    :collapse-transition="false"
                    :default-active="route.path">
                    <NavigationMenuItem
                        v-for="item in navigation.items || []"
                        :key="item.type === 'group' ? item.id : item.type === 'page' ? item.page : item.url"
                        :item="item" />
                </el-menu>
            </div>
        </aside>
        <header class="topbar">
            <el-button
                class="menu-toggle"
                @click="sidebarOpen = !sidebarOpen"
                :aria-expanded="sidebarOpen"
                aria-label="Toggle sidebar">
                <i class="fa-solid fa-bars" aria-hidden="true"></i>
            </el-button>
            <NavigationBreadcrumb v-if="preferences.breadcrumbs" />
            <router-link v-for="page in topbarPages" :key="page.page" :to="{ name: page.page }">
                {{ page.titleKey ? t(page.titleKey, page.title) : page.title }}
            </router-link>
            <span class="topbar-spacer"></span>
            <TopbarActions @logout="logoutWorkspace" />
        </header>
        <WorkspaceTabs v-if="preferences.showTabs" />
        <main class="app-main">
            <div class="app-content">
                <router-view v-slot="{ Component }">
                    <template v-for="tab in workspace.tabs" :key="`${tab.name}:${tab.revision ?? 0}`">
                        <keep-alive>
                            <component :is="Component" v-if="route.name === tab.name" />
                        </keep-alive>
                    </template>
                    <component :is="Component" v-if="route.name === 'app-not-found'" />
                </router-view>
            </div>
        </main>
        <footer v-if="preferences.showFooter" class="app-footer">
            <strong>Copyright © {{ new Date().getFullYear() }} CustomerBot.</strong>
            <span class="footer-version">
                {{ t('Version', '版本') }} {{ state.session.application?.version }}
                <template v-if="state.session.application?.releaseDate">
                    [{{ dayjs(state.session.application.releaseDate).format('YYYY-MM-DD') }}]
                </template>
            </span>
        </footer>
        <ChatWidget :class="{ 'footer-chat': route.name === 'settings' }" />
    </div>
</template>
<style>
.customerbot-layout {
    --topbar-height: 56px;
    --tabs-height: 36px;
    --sidebar-width: 232px;
    --workspace-gutter: clamp(12px, 1.5vw, 20px);
    display: grid;
    grid-template-columns: var(--sidebar-width) minmax(0, 1fr);
    grid-template-rows: var(--topbar-height) var(--tabs-height) 1fr auto;
    grid-template-areas: 'sidebar topbar' 'sidebar tabs' 'sidebar main' 'sidebar footer';
    min-height: 100dvh;
}
.customerbot-layout.tabs-hidden {
    --tabs-height: 0px;
}
.header-fixed .topbar,
.header-fixed .workspace-tabs {
    position: sticky;
    top: 0;
    z-index: 20;
}
.header-fixed .workspace-tabs {
    top: var(--topbar-height);
    z-index: 19;
}
@media (min-width: 701px) {
    .customerbot-layout.collapsed {
        grid-template-columns: 64px minmax(0, 1fr);
    }
    .collapsed .sidebar-brand {
        justify-content: center;
        padding: 0;
    }
    .collapsed .brand-text,
    .collapsed .sidebar-wrapper .external-label {
        display: none;
    }
    .collapsed .sidebar-wrapper {
        padding-inline: 6px;
    }
    .collapsed .sidebar-wrapper > .el-menu--collapse {
        --el-menu-base-level-padding: 16px;
    }
    .collapsed .menu-icon {
        margin-inline-end: 0;
    }
}
.app-sidebar {
    grid-area: sidebar;
    position: sticky;
    top: 0;
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
    height: 100dvh;
    overflow: auto;
    background: var(--app-sidebar);
    color: var(--app-sidebar-text);
}
.sidebar-brand {
    display: flex;
    align-items: center;
    height: var(--topbar-height);
    padding-inline: 16px;
    border-block-end: 1px solid #ffffff38;
}
.brand-link {
    display: flex;
    align-items: center;
    gap: 10px;
    min-width: 0;
    color: #fff;
    font-weight: 700;
    font-size: 16px;
}
.brand-link:hover {
    color: #fff;
    text-decoration: none;
}
.brand-text {
    min-width: 0;
    overflow-wrap: anywhere;
}
.brand-link i {
    display: grid;
    place-items: center;
    width: 30px;
    height: 30px;
    flex: 0 0 30px;
    background: var(--app-brand);
    color: #fff;
    border-radius: 8px;
    font-size: 13px;
}
.sidebar-wrapper {
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
    padding: 12px 12px 16px;
}
.app-sidebar .el-menu,
.sidebar-menu-popper .el-menu {
    --el-menu-item-height: 40px;
    --el-menu-sub-item-height: 36px;
    --el-menu-base-level-padding: 12px;
    min-width: 0;
    border: 0;
}
.app-sidebar .el-menu {
    --el-menu-bg-color: transparent;
    --el-menu-text-color: var(--app-sidebar-text);
    --el-menu-hover-bg-color: var(--app-sidebar-hover);
    --el-menu-active-color: #fff;
    --el-menu-item-font-size: 14px;
}
.sidebar-wrapper > .el-menu {
    width: 100%;
}
.sidebar-wrapper > .el-menu > .el-sub-menu > .el-sub-menu__title {
    font-weight: 500;
}
:is(.app-sidebar, .sidebar-menu-popper) :is(.el-menu-item, .el-sub-menu__title) {
    height: auto;
    min-height: var(--el-menu-item-height);
    padding-block: 7px;
    margin-block-end: 2px;
    border-radius: 7px;
}
:is(.app-sidebar, .sidebar-menu-popper) .menu-label {
    min-inline-size: 0;
    line-height: normal;
    white-space: normal;
    overflow-wrap: anywhere;
}
.app-sidebar .el-menu--inline {
    --el-menu-level-padding: 0px;
    margin-block: 2px 5px;
    margin-inline-start: 21px;
    padding-inline-start: 12px;
}
.app-sidebar .el-menu--inline .el-menu-item {
    min-height: var(--el-menu-sub-item-height);
}
.app-sidebar .el-menu--inline .el-menu-item > .menu-icon {
    display: none;
}
.sidebar-menu-popper .el-menu--popup {
    min-inline-size: 172px;
    max-inline-size: min(300px, calc(100vw - 24px));
    padding: 5px;
}
.app-sidebar .el-menu-item.is-active {
    background: var(--app-sidebar-active);
    font-weight: 500;
}
.app-sidebar .el-sub-menu .el-menu-item.is-active::after {
    content: '';
    flex: 0 0 5px;
    width: 5px;
    height: 5px;
    margin-inline-start: auto;
    border-radius: 50%;
    background: #ffffffcb;
}
.app-sidebar .el-sub-menu .el-menu-item.is-active .menu-label {
    margin-inline-end: 8px;
}
.app-sidebar a.el-menu-item:hover {
    text-decoration: none;
}
.menu-icon {
    width: 18px;
    flex: 0 0 18px;
    margin-inline-end: 10px;
    font-size: 0.8125rem;
    text-align: center;
}
.topbar {
    display: flex;
    align-items: center;
    grid-area: topbar;
    gap: 12px;
    min-width: 0;
    padding: 0 var(--workspace-gutter);
    background: var(--app-surface);
    border-bottom: 1px solid var(--app-border);
}
.topbar > a,
.topbar .menu-toggle {
    color: var(--app-muted);
}
.topbar .menu-toggle {
    width: 32px;
    height: 32px;
    padding: 0;
    border: 0;
}
.topbar-spacer {
    flex: 1;
}
.app-main {
    grid-area: main;
    min-width: 0;
}
.app-content {
    padding: 8px var(--workspace-gutter) 18px;
}
.app-footer {
    grid-area: footer;
    padding: 14px var(--workspace-gutter);
    padding-right: 148px;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    flex-wrap: wrap;
    color: var(--app-muted);
    font-size: 12px;
}
.app-footer strong {
    font-weight: 500;
}
/* Keep the launcher clear of the switches at the right edge of the settings page. */
.customerbot-layout .footer-chat:not(.positioned) {
    grid-area: footer;
    position: relative;
    inset: auto;
    align-self: center;
    justify-self: right;
    margin: 0 var(--workspace-gutter) 12px;
}
.sidebar-backdrop {
    display: none;
}
@media (max-width: 700px), (pointer: coarse) {
    .app-sidebar .el-menu {
        --el-menu-item-height: 44px;
        --el-menu-sub-item-height: 44px;
    }
}
@media (max-width: 700px) {
    .customerbot-layout.collapsed .app-sidebar {
        display: none;
    }
    .customerbot-layout {
        grid-template-columns: 0 minmax(0, 1fr);
    }
    .customerbot-layout .app-sidebar {
        position: fixed;
        inset-block: 0;
        inset-inline-start: 0;
        width: min(var(--sidebar-width), calc(100vw - 36px));
        z-index: 31;
    }
    .sidebar-backdrop {
        display: block;
        position: fixed;
        inset: 0;
        z-index: 30;
        border: 0;
        background: #10233580;
    }
    .topbar {
        gap: 8px;
    }
    .topbar > a {
        display: none;
    }
}
</style>
