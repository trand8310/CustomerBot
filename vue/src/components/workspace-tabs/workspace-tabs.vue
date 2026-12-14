<script setup lang="ts">
import { computed, nextTick, ref, shallowRef } from 'vue';
import { useElementSize, useResizeObserver } from '@vueuse/core';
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
const tabElements = ref<HTMLElement[]>([]);
const widths = shallowRef(new Map<string, number>());
const { width: availableWidth } = useElementSize(strip);
useResizeObserver(tabElements, () => {
    widths.value = new Map(
        tabElements.value.map((el) => {
            const label = el.querySelector('a span')!;
            const clipped = Math.max(0, label.scrollWidth - label.clientWidth);
            return [el.dataset.tab!, el.getBoundingClientRect().width + clipped];
        })
    );
});
const gap = 6;
const moreWidth = 32;

const tabs = computed(() =>
    workspace.tabs.map((tab) => {
        const page = navigation.pages.find((item) => item.page === tab.name)!;
        return { ...tab, icon: page.icon, title: page.titleKey ? t(page.titleKey, page.title) : page.title };
    })
);
const overflowTabs = computed(() => {
    const items = tabs.value;
    if (!availableWidth.value || items.some((tab) => !widths.value.has(tab.name))) return [];
    const width = (name: string) => widths.value.get(name)!;
    const total = items.reduce((sum, tab) => sum + width(tab.name) + gap, -gap);
    if (total <= availableWidth.value) return [];

    const active = items.find((tab) => tab.name === route.name);
    let remaining = availableWidth.value - moreWidth - (active ? width(active.name) + gap : 0);
    return items.filter((tab) => {
        if (tab === active) return false;
        const needed = width(tab.name) + gap;
        if (needed > remaining) return true;
        remaining -= needed;
        return false;
    });
});
const hiddenNames = computed(() => new Set(overflowTabs.value.map((tab) => tab.name)));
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
    <nav
        @contextmenu.prevent="openMenu"
        ref="strip"
        class="workspace-tabs"
        :style="{ gap: gap + 'px', '--more-width': moreWidth + 'px' }"
        :aria-label="t('Pages', '页面')">
        <div
            v-for="tab in tabs"
            :key="tab.name"
            ref="tabElements"
            :data-tab="tab.name"
            :inert="hiddenNames.has(tab.name)"
            class="workspace-tab"
            :class="{ active: route.name === tab.name, overflowed: hiddenNames.has(tab.name) }">
            <router-link :to="tab.fullPath">
                <i :class="['fa-solid', tab.icon]" aria-hidden="true"></i>
                <span>{{ tab.title }}</span>
            </router-link>
            <button
                v-if="tab.name !== 'home'"
                type="button"
                :aria-label="t('Close', '关闭') + ' ' + tab.title"
                @click="run('close', tab.name)">
                <i class="fa-solid fa-xmark" aria-hidden="true"></i>
            </button>
        </div>
        <el-dropdown
            v-if="overflowTabs.length"
            class="more-tabs"
            trigger="click"
            placement="bottom-end"
            :max-height="320"
            @command="router.push($event)">
            <button
                class="more-button"
                type="button"
                :title="t('MoreTabs', '更多标签') + ' (' + overflowTabs.length + ')'">
                <i class="fa-solid fa-ellipsis" aria-hidden="true"></i>
            </button>
            <template #dropdown>
                <el-dropdown-menu>
                    <el-dropdown-item v-for="tab in overflowTabs" :key="tab.name" :command="tab.fullPath">
                        <i :class="['fa-solid', 'fa-fw', tab.icon]" aria-hidden="true"></i>
                        {{ tab.title }}
                    </el-dropdown-item>
                </el-dropdown-menu>
            </template>
        </el-dropdown>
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
    align-items: flex-end;
    position: relative;
    overflow: clip;
    min-width: 0;
    padding: 4px var(--workspace-gutter) 0;
    background: linear-gradient(
        180deg,
        color-mix(in srgb, var(--app-surface) 50%, var(--app-canvas)),
        var(--app-canvas)
    );
    border-bottom: 1px solid var(--app-border);
}

.workspace-tab.overflowed {
    position: absolute;
    visibility: hidden;
    pointer-events: none;
}

.workspace-tab {
    position: relative;
    display: flex;
    align-items: center;
    flex: none;
    height: 32px;
    margin-top: 0;
    color: var(--app-muted);
    background: transparent;
    border: 1px solid transparent;
    border-bottom-color: transparent;
    border-radius: 8px 8px 0 0;
    transition:
        color 160ms ease,
        background-color 160ms ease,
        border-color 160ms ease,
        transform 160ms ease;
}

.workspace-tab.active {
    min-width: 0;
    z-index: 1;
    color: var(--app-accent);
    background: var(--app-surface);
    border-color: var(--app-border);
    border-bottom-width: 2px;
    border-bottom-color: var(--app-accent);
    box-shadow: 0 -2px 8px #1d3c5a08;
    font-weight: 600;
}

.workspace-tab a {
    display: inline-flex;
    align-items: center;
    align-self: stretch;
    min-width: 0;
    gap: 8px;
    padding-inline: 11px;
    color: inherit;
    font-size: 13px;
    line-height: 1;
    text-decoration: none;
    white-space: nowrap;
}

.workspace-tabs:has(.more-tabs) .workspace-tab.active,
.workspace-tab:only-child {
    flex-shrink: 1;
}

.workspace-tab a span {
    overflow: hidden;
    text-overflow: ellipsis;
}

.workspace-tab a > i {
    flex: none;
    font-size: 12px;
    opacity: 0.72;
}

.workspace-tab.active a > i {
    color: var(--app-accent);
    opacity: 1;
}

.workspace-tab:not(.active):hover {
    color: var(--app-accent);
    background: var(--app-surface);
    border-color: var(--app-border);
    transform: translateY(-1px);
}

.workspace-tab:has(button) a {
    padding-inline-end: 30px;
}

.workspace-tab button {
    position: absolute;
    top: 50%;
    inset-inline-end: 5px;
    transform: translateY(-50%);
    display: grid;
    place-items: center;
    width: 19px;
    height: 19px;
    padding: 0;
    font-size: 10px;
    border: 0;
    border-radius: 5px;
    color: inherit;
    background: transparent;
    opacity: 0;
    pointer-events: none;
    cursor: pointer;
    transition:
        color 140ms ease,
        background-color 140ms ease,
        opacity 140ms ease;
}

.workspace-tab:hover button,
.workspace-tab.active button,
.workspace-tab:focus-within button {
    opacity: 0.72;
    pointer-events: auto;
}

.workspace-tab button:hover,
.workspace-tab button:focus-visible {
    color: var(--el-color-primary-dark-2);
    background: var(--el-color-primary-light-9);
    opacity: 1;
}

.more-tabs {
    flex: none;
    align-self: center;
}

.more-button {
    display: grid;
    place-items: center;
    width: var(--more-width);
    height: 26px;
    padding: 0;
    border: 1px solid var(--app-border);
    border-radius: 7px;
    background: var(--app-surface);
    color: var(--app-muted);
    cursor: pointer;
    transition:
        color 160ms ease,
        background-color 160ms ease,
        border-color 160ms ease;
}

.more-button:hover,
.more-button:focus-visible {
    color: var(--app-accent);
    background: var(--app-surface);
    border-color: var(--el-color-primary-light-7);
}

.workspace-tab a:focus-visible,
.more-button:focus-visible {
    outline: 2px solid var(--app-accent);
    outline-offset: -2px;
}

@media (max-width: 700px) {
    .workspace-tab a {
        gap: 6px;
        padding-inline: 9px;
        font-size: 12px;
    }
    .workspace-tab:has(button) a {
        padding-inline-end: 27px;
    }
}
</style>
