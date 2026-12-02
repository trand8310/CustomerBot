<script setup lang="ts">
import { computed, ref, watchPostEffect } from 'vue';
import { useRoute } from 'vue-router';
import { t } from '../../api';
import type { NavigationItem } from '../../api/navigation';
import { useNavigationStore } from '../../store/navigation';

const navigation = useNavigationStore();
const route = useRoute();
const trail = ref<HTMLElement>();

function findPath(items: NavigationItem[], name: string): NavigationItem[] {
    for (const item of items) {
        if (item.type === 'page' && item.page === name) return [item];
        if (item.type === 'group') {
            const children = findPath(item.children, name);
            if (children.length) return [item, ...children];
        }
    }
    return [];
}

const crumbs = computed(() => {
    const home = navigation.pages.find((page) => page.page === 'home');
    const path = findPath(navigation.items ?? [], String(route.name));
    if (home && route.name !== 'home') path.unshift(home);
    return path
        .map((item) => ({
            title: item.titleKey ? t(item.titleKey, item.title) : item.title,
            home: item.type === 'page' && item.page === 'home',
        }))
        .concat(route.name === 'app-not-found' ? [{ title: '404', home: false }] : []);
});

watchPostEffect(() => {
    if (crumbs.value.length && trail.value) trail.value.scrollLeft = trail.value.scrollWidth;
});
</script>

<template>
    <nav ref="trail" class="navigation-breadcrumb" :aria-label="t('Breadcrumb', '当前位置')">
        <ol>
            <li v-for="(crumb, index) in crumbs" :key="index">
                <span v-if="index" class="separator" aria-hidden="true">/</span>
                <router-link v-if="crumb.home && index < crumbs.length - 1" :to="{ name: 'home' }">
                    {{ crumb.title }}
                </router-link>
                <span v-else :aria-current="index === crumbs.length - 1 ? 'page' : undefined">{{ crumb.title }}</span>
            </li>
        </ol>
    </nav>
</template>

<style scoped>
.navigation-breadcrumb {
    min-width: 0;
    overflow-x: auto;
    scrollbar-width: none;
    color: var(--app-muted);
    font-size: 13px;
}
ol,
li {
    display: flex;
    align-items: center;
    gap: 8px;
    white-space: nowrap;
}
ol {
    margin: 0;
    padding: 0;
    list-style: none;
}
a {
    color: inherit;
}
.separator {
    color: var(--app-muted);
    opacity: 0.6;
}
[aria-current='page'] {
    color: var(--app-text);
    font-weight: 600;
}
</style>
