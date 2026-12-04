<script setup lang="ts">
import { computed } from 'vue';
import { useRouter } from 'vue-router';
import { permitted, t } from '../../api';
import type { NavigationItem } from '../../api/navigation';

const { item } = defineProps<{ item: NavigationItem }>();
const router = useRouter();
const title = computed(() => (item.titleKey ? t(item.titleKey, item.title) : item.title));

function isVisible(entry: NavigationItem): boolean {
    if (entry.type === 'group') return entry.children.length === 0 || entry.children.some(isVisible);
    if (entry.type === 'external') return true;
    const route = router.resolve({ name: entry.page });
    return entry.menu !== false && (!route.meta.permission || permitted(String(route.meta.permission)));
}
</script>

<template>
    <template v-if="isVisible(item)">
        <el-menu-item
            v-if="item.type === 'group' && !item.children.length"
            :index="'group:' + item.id"
            :aria-label="title"
            :title="title"
            disabled>
            <i :class="['fa-solid', item.icon || 'fa-folder', 'menu-icon']" aria-hidden="true"></i>
            <template #title><span class="menu-label">{{ title }}</span></template>
        </el-menu-item>
        <el-sub-menu v-else-if="item.type === 'group'" :index="'group:' + item.id">
            <template #title>
                <i :class="['fa-solid', item.icon || 'fa-folder', 'menu-icon']" aria-hidden="true"></i>
                <span class="menu-label">{{ title }}</span>
            </template>
            <navigation-menu-item
                v-for="child in item.children"
                :key="child.type === 'group' ? child.id : child.type === 'page' ? child.page : child.url"
                :item="child" />
        </el-sub-menu>
        <el-menu-item
            v-else-if="item.type === 'page'"
            :index="router.resolve({ name: item.page }).path"
            :aria-label="title"
            :route="{ name: item.page }">
            <i :class="['fa-solid', item.icon || 'fa-file-lines', 'menu-icon']" aria-hidden="true"></i>
            <template #title><span class="menu-label">{{ title }}</span></template>
        </el-menu-item>
        <li v-else role="none">
            <a
                class="el-menu-item"
                role="menuitem"
                :title="title"
                :aria-label="title"
                :href="item.url"
                target="_blank"
                rel="noopener noreferrer">
                <i
                    :class="['fa-solid', item.icon || 'fa-arrow-up-right-from-square', 'menu-icon']"
                    aria-hidden="true"></i>
                <span class="menu-label external-label">{{ title }}</span>
            </a>
        </li>
    </template>
</template>
