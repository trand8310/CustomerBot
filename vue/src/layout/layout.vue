<script setup lang="ts">
import { computed, onScopeDispose, watch } from 'vue';
import { useLocalStorage, useMediaQuery } from '@vueuse/core';
import { useRoute, useRouter } from 'vue-router';
import WorkspaceTabs from '../components/workspace-tabs/workspace-tabs.vue';
import { useWorkspaceTabs } from '../store/workspace-tabs';
import dayjs from 'dayjs';
import { state, permitted, logout, t } from '../api';
import { usePermissionSync } from '../composables/permission-sync';
import TopbarActions from '../components/topbar-actions/topbar-actions.vue';
import NavigationBreadcrumb from '../components/navigation-breadcrumb/navigation-breadcrumb.vue';
import NavigationMenuItem from '../components/navigation-menu/navigation-menu-item.vue';
import { useNavigationStore } from '../store/navigation';

const route = useRoute(),
    router = useRouter();

usePermissionSync();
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

const storageKey =
    'customerbot:workspace:v1:' +
    JSON.stringify([
        state.session?.tenant?.id ?? state.session?.tenant?.tenancyName ?? null,
        state.session?.user?.id ?? state.session?.user?.userName,
    ]);
workspace.visit('home', router.resolve({ name: 'home' }).fullPath);
workspace.restore(
    storageKey,
    (tab) => pages.value.has(tab.name) && tab.fullPath.startsWith('/') && router.resolve(tab.fullPath).name === tab.name
);
const stopSaving = workspace.$subscribe(
    () => {
        try {
            sessionStorage.setItem(storageKey, JSON.stringify(workspace.tabs));
        } catch {
            // Keep the live workspace usable when browser storage is full or disabled.
        }
    },
    { flush: 'sync' }
);
onScopeDispose(() => {
    stopSaving();
    workspace.$reset();
});
function logoutWorkspace() {
    try {
        sessionStorage.removeItem(storageKey);
    } finally {
        logout();
    }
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
const desktopSidebarOpen = useLocalStorage('customerbot:sidebar:desktop-open', true);
const mobileSidebarOpen = useLocalStorage('customerbot:sidebar:mobile-open', false);
const sidebarOpen = computed({
    get: () => (mobile.value ? mobileSidebarOpen.value : desktopSidebarOpen.value),
    set: (open: boolean) => {
        if (mobile.value) mobileSidebarOpen.value = open;
        else desktopSidebarOpen.value = open;
    },
});

watch(
    () => route.path,
    () => {
        if (mobile.value) mobileSidebarOpen.value = false;
    }
);
</script>
<template>
    <div v-if="state.session?.user" class="customerbot-layout" :class="{ collapsed: !sidebarOpen }">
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
            <NavigationBreadcrumb />
            <router-link v-for="page in topbarPages" :key="page.page" :to="{ name: page.page }">
                {{ page.titleKey ? t(page.titleKey, page.title) : page.title }}
            </router-link>
            <span class="topbar-spacer"></span>
            <TopbarActions @logout="logoutWorkspace" />
        </header>
        <WorkspaceTabs />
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
        <footer class="app-footer">
            <strong>Copyright © {{ new Date().getFullYear() }} CustomerBot.</strong>
            <span class="footer-version">
                {{ t('Version', '版本') }} {{ state.session.application?.version }}
                <template v-if="state.session.application?.releaseDate">
                    [{{ dayjs(state.session.application.releaseDate).format('YYYYDDMM') }}]
                </template>
            </span>
        </footer>
    </div>
</template>
<style>
.customerbot-layout {
    --topbar-height: 56px;
    --sidebar-width: 250px;
    --workspace-gutter: clamp(12px, 1.5vw, 20px);
    display: grid;
    grid-template-columns: var(--sidebar-width) minmax(0, 1fr);
    grid-template-rows: var(--topbar-height) 36px 1fr auto;
    grid-template-areas: 'sidebar topbar' 'sidebar tabs' 'sidebar main' 'sidebar footer';
    min-height: 100dvh;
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
        padding: 10px 4px 0;
    }
    .collapsed .el-menu--collapse {
        width: 100%;
        --el-menu-base-level-padding: 18px;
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
    background: #162e50;
    color: #b7c8d6;
}
.sidebar-brand {
    display: flex;
    align-items: center;
    height: var(--topbar-height);
    padding: 0 12px;
    border-bottom: 1px solid #ffffff38;
}
.brand-link {
    display: flex;
    align-items: center;
    gap: 11px;
    color: #fff;
    font-weight: 700;
    font-size: 16px;
}
.brand-link:hover {
    color: #fff;
}
.brand-link i {
    display: grid;
    place-items: center;
    width: 30px;
    height: 30px;
    flex: 0 0 30px;
    background: #3977d4;
    color: #fff;
    border-radius: 9px;
}
.sidebar-wrapper {
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
    padding: 8px 7px 0;
}
.sidebar-wrapper > .el-menu > .el-sub-menu > .el-sub-menu__title {
    font-weight: 500;
}
.app-sidebar .el-sub-menu .el-menu-item {
    margin-inline-start: 6px;
    padding-inline-start: calc(
        var(--el-menu-base-level-padding) + var(--el-menu-level) * var(--el-menu-level-padding) - 6px
    );
    height: 40px;
    min-height: 40px;
    font-size: 14px;
}
.app-sidebar .el-sub-menu .el-menu-item .menu-icon {
    font-size: 12px;
}
.app-sidebar .el-sub-menu .el-menu-item.is-active::after {
    content: '';
    width: 5px;
    height: 5px;
    border-radius: 50%;
    background: #c3ddff;
    margin-inline-start: auto;
}
.app-sidebar .el-menu {
    --el-menu-bg-color: transparent;
    --el-menu-text-color: #b7c8d6;
    --el-menu-hover-bg-color: #223e62;
    --el-menu-active-color: #fff;
    --el-menu-item-height: 40px;
    --el-menu-sub-item-height: 40px;
    --el-menu-base-level-padding: 16px;
    --el-menu-level-padding: 10px;
    width: 100%;
    min-width: 0;
    box-sizing: border-box;
    border: 0;
}
.app-sidebar .el-menu-item,
.app-sidebar .el-sub-menu__title {
    border-radius: 5px;
    margin-bottom: 3px;
    font-size: 14px;
}
.app-sidebar .el-menu-item.is-active {
    background: #24599e;
    font-weight: 500;
}
.app-sidebar a {
    color: inherit;
}
.sidebar-brand .brand-link {
    color: #fff;
}
.menu-icon {
    width: 20px;
    margin-inline-end: 9px;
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
    padding: clamp(12px, 1.5vw, 18px) var(--workspace-gutter);
}
.app-footer {
    grid-area: footer;
    padding: 14px var(--workspace-gutter);
    display: flex;
    justify-content: space-between;
    gap: 8px;
    flex-wrap: wrap;
    color: var(--app-muted);
    font-size: 12px;
}
.app-footer strong {
    font-weight: 500;
}
.sidebar-backdrop {
    display: none;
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
        inset: 0 auto 0 0;
        width: var(--sidebar-width);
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
