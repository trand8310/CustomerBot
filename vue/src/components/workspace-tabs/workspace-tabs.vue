<script setup lang="ts">
import { computed, nextTick, ref, shallowRef, watchPostEffect } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import type { DropdownInstance } from 'element-plus';
import { t } from '../../api';
import { useNavigationStore } from '../../store/navigation';
import { useWorkspaceTabs } from '../../store/workspace-tabs';

const route = useRoute();
const router = useRouter();
const navigation = useNavigationStore();
const workspace = useWorkspaceTabs();
const strip = ref<HTMLElement>();
watchPostEffect(() => {
    if (route.fullPath && strip.value) {
        const active = strip.value.querySelector<HTMLElement>('[aria-current="page"]')?.parentElement;
        if (!active) return;
        const bounds = active.getBoundingClientRect();
        const viewport = strip.value.getBoundingClientRect();
        if (bounds.right > viewport.right) strip.value.scrollLeft += bounds.right - viewport.right;
        else if (bounds.left < viewport.left) strip.value.scrollLeft += bounds.left - viewport.left;
    }
});

const tabs = computed(() =>
    workspace.tabs.map((tab) => {
        const page = navigation.pages.find((item) => item.page === tab.name)!;
        return { ...tab, icon: page.icon, title: page.titleKey ? t(page.titleKey, page.title) : page.title };
    })
);
const commands = [
    { id: 'refresh', key: 'Refresh', label: '刷新', icon: 'fa-rotate-right' },
    { id: 'close', key: 'Close', label: '关闭', icon: 'fa-xmark' },
    { id: 'others', key: 'CloseOtherTabs', label: '关闭其它', icon: 'fa-layer-group' },
    { id: 'left', key: 'CloseLeftTabs', label: '关闭左侧', icon: 'fa-arrow-left' },
    { id: 'right', key: 'CloseRightTabs', label: '关闭右侧', icon: 'fa-arrow-right' },
    { id: 'all', key: 'CloseAllTabs', label: '关闭所有', icon: 'fa-minus' },
] as const;
type Command = (typeof commands)[number]['id'];
const dropdown = ref<DropdownInstance>();
const anchor = shallowRef<DOMRect>();
const target = ref('');
const menuVersion = ref(0);
const virtualRef = computed(() => ({ getBoundingClientRect: () => anchor.value! }));

async function openMenu(event: MouseEvent) {
    const element = event.target instanceof Element ? event.target.closest<HTMLElement>('[data-tab]') : null;
    target.value = element?.dataset.tab ?? String(route.name);
    if (!workspace.tabs.some((tab) => tab.name === target.value)) target.value = 'home';
    anchor.value = new DOMRect(event.clientX, event.clientY, 0, 0);
    menuVersion.value++;
    await nextTick();
    dropdown.value?.handleOpen();
}

function removable(command: Command, name: string) {
    const index = workspace.tabs.findIndex((tab) => tab.name === name);
    if (index < 0) return [];
    return workspace.tabs
        .filter(
            (tab, i) =>
                tab.name !== 'home' &&
                (command === 'all' ||
                    (command === 'close' && i === index) ||
                    (command === 'others' && i !== index) ||
                    (command === 'left' && i < index) ||
                    (command === 'right' && i > index))
        )
        .map((tab) => tab.name);
}
async function run(command: Command, name = target.value) {
    const tab = workspace.tabs.find((item) => item.name === name);
    if (!tab) return;
    if (command === 'refresh') {
        if (route.name !== name && (await router.push(tab.fullPath))) return;
        tab.revision = (tab.revision ?? 0) + 1;
        return;
    }
    const removed = removable(command, name);
    if (removed.includes(String(route.name))) {
        const index = workspace.tabs.indexOf(tab);
        const destination =
            command === 'close' ? workspace.tabs[index - 1] : command === 'all' ? workspace.tabs[0] : tab;
        if (!destination || (await router.replace(destination.fullPath))) return;
    }
    workspace.closeMany(removed);
}
</script>
<template>
    <nav @contextmenu.prevent="openMenu" ref="strip" class="workspace-tabs" :aria-label="t('Pages', '页面')">
        <div
            v-for="tab in tabs"
            :key="tab.name"
            :data-tab="tab.name"
            class="workspace-tab"
            :class="{ active: route.name === tab.name }">
            <router-link :to="tab.fullPath">
                <i :class="['fa-solid', tab.icon]" aria-hidden="true"></i>
                {{ tab.title }}
            </router-link>
            <button
                v-if="tab.name !== 'home'"
                type="button"
                :aria-label="t('Close', '关闭') + ' ' + tab.title"
                @click="run('close', tab.name)">
                <i class="fa-solid fa-xmark" aria-hidden="true"></i>
            </button>
        </div>
    </nav>
    <el-dropdown
        v-if="anchor"
        :key="menuVersion"
        ref="dropdown"
        virtual-triggering
        :virtual-ref="virtualRef"
        trigger="contextmenu"
        placement="bottom-start"
        :show-arrow="false"
        :popper-options="{ modifiers: [{ name: 'offset', options: { offset: [0, 2] } }] }"
        @command="run($event)">
        <template #dropdown>
            <el-dropdown-menu>
                <el-dropdown-item
                    v-for="command in commands"
                    :key="command.id"
                    :command="command.id"
                    :disabled="command.id !== 'refresh' && !removable(command.id, target).length">
                    <i class="fa-solid fa-fw" :class="command.icon" aria-hidden="true"></i>
                    {{ t(command.key, command.label) }}
                </el-dropdown-item>
            </el-dropdown-menu>
        </template>
    </el-dropdown>
</template>
<style scoped>
.workspace-tabs {
    grid-area: tabs;
    display: flex;
    align-items: stretch;
    overflow-x: auto;
    min-width: 0;
    padding-inline: var(--workspace-gutter);
    gap: 6px;
    background: var(--app-surface);
    border-bottom: 1px solid var(--app-border);
    scrollbar-width: thin;
}
.workspace-tab {
    position: relative;
    display: flex;
    align-items: center;
    flex: none;
    color: var(--app-muted);
    border-bottom: 2px solid transparent;
}
.workspace-tab.active {
    color: var(--app-accent);
    border-color: currentColor;
    background: var(--el-color-primary-light-9);
    font-weight: 600;
}
.workspace-tab a {
    display: inline-flex;
    align-items: center;
    align-self: stretch;
    gap: 7px;
    padding-inline: 9px;
    color: inherit;
    text-decoration: none;
    white-space: nowrap;
}
.workspace-tab a > i {
    font-size: 12px;
}
.workspace-tab:not(.active):hover a {
    background: var(--app-canvas);
    color: var(--app-accent);
}
.workspace-tab:has(button) a {
    padding-right: 38px;
}
.workspace-tab button {
    position: absolute;
    top: 2px;
    right: 4px;
    display: grid;
    place-items: center;
    padding: 0;
    font-size: 11px;
    border: 0;
    border-radius: 4px;
    color: inherit;
    background: transparent;
    cursor: pointer;
    width: 24px;
    height: 24px;
}
.workspace-tab button:hover,
.workspace-tab button:focus-visible {
    color: var(--el-color-primary-dark-2);
    background: var(--el-color-primary-light-7);
}
.workspace-tab:not(.active):not(:hover):not(:focus-within) button {
    display: none;
}
</style>
