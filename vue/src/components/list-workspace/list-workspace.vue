<script setup lang="ts">
import { t } from '../../api';

defineProps<{ title: string; busy: boolean; hideCreate?: boolean }>();
defineEmits<{ create: []; refresh: []; search: []; clear: [] }>();
</script>
<template>
    <section class="list-workspace" :aria-label="title">
        <div class="list-toolbar card-heading">
            <form class="list-filters" role="search" @submit.prevent="$emit('search')">
                <slot name="filters" />
                <div class="filter-actions">
                    <el-button type="primary" plain native-type="submit">
                        <i class="fa-solid fa-magnifying-glass" aria-hidden="true"></i>
                        {{ t('Search', '搜索') }}
                    </el-button>
                    <el-button text @click="$emit('clear')">{{ t('Clear', '清除') }}</el-button>
                </div>
            </form>
            <div class="list-actions">
                <el-button v-if="!hideCreate" type="primary" @click="$emit('create')">
                    <i class="fa-solid fa-plus" aria-hidden="true"></i>
                    {{ t('Create', '新建') }}
                </el-button>
                <el-button
                    class="refresh-button"
                    :loading="busy"
                    :aria-label="t('Refresh', '刷新')"
                    :title="t('Refresh', '刷新')"
                    @click="$emit('refresh')">
                    <i v-if="!busy" class="fa-solid fa-rotate-right" aria-hidden="true"></i>
                </el-button>
            </div>
        </div>
        <slot />
        <footer class="list-pager"><slot name="pager" /></footer>
    </section>
</template>
<style scoped>
.list-workspace {
    min-width: 0;
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: 7px;
    box-shadow: 0 2px 6px #17345108;
}
.list-toolbar,
.list-filters,
.filter-actions,
.list-actions {
    display: flex;
    align-items: center;
}
.list-toolbar {
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 12px 24px;
    padding: 8px 18px;
    border-bottom: 1px solid var(--app-border);
}
.list-filters {
    flex: 1 1 auto;
    min-width: 0;
    flex-wrap: wrap;
    gap: 8px;
}
.list-filters :deep(.el-input) {
    width: min(250px, 100%);
}
.filter-actions,
.list-actions {
    gap: 6px;
}
.list-actions {
    margin-inline-start: auto;
}
.list-toolbar :deep(.el-button + .el-button) {
    margin: 0;
}
.list-toolbar i {
    margin-inline-end: 6px;
}
.refresh-button {
    width: 32px;
    padding: 0;
}
.refresh-button i {
    margin: 0;
}
.list-pager {
    display: flex;
    justify-content: flex-end;
    padding: 14px 18px;
}
.list-pager :deep(.el-pagination) {
    max-width: 100%;
    flex-wrap: wrap;
    row-gap: 6px;
    justify-content: flex-end;
}
@media (max-width: 700px) {
    .list-toolbar,
    .list-pager {
        padding: 12px;
    }
    .list-filters {
        flex-basis: 100%;
    }
    .list-filters :deep(.el-input) {
        width: 100%;
    }
}
</style>
