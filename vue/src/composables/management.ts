import { ref, shallowRef, onMounted, watch } from 'vue';
import { useRoute } from 'vue-router';
import { ElMessage, ElMessageBox } from 'element-plus';
import { t } from '../api';
import { useWorkspaceTabs } from '../store/workspace-tabs';
import { pageSizes, usePreferencesStore } from '../store/preferences';
import type { crudApi } from '../api/crud';
export interface ManagementOptions {
    kind: 'User' | 'Role' | 'Tenant' | 'Product' | 'Supplier';
    api: ReturnType<typeof crudApi>;
    warningKey: string;
}
export function useManagement<Row = any>(options: ManagementOptions) {
    const route = useRoute();
    const tab = useWorkspaceTabs().tabs.find((item) => item.name === route.name);
    const preferences = usePreferencesStore();
    const saved = preferences.rememberListState ? tab?.list : undefined;
    const busy = ref(false),
        rows = shallowRef<Row[]>([]),
        total = ref(0),
        pageNum = ref(saved?.pageNum ?? 1),
        pageSize = ref(saved && pageSizes.includes(saved.pageSize) ? saved.pageSize : preferences.pageSize),
        keyword = ref(saved?.keyword ?? String(route.query[options.kind === 'User' ? 'filterText' : 'keyword'] || '')),
        active = ref<boolean | '' | undefined>(saved?.active ?? ''),
        sort = ref(saved?.sort ?? '');
    const [prop, direction] = sort.value.split(' ');
    const defaultSort = prop
        ? { field: prop, order: direction === 'ASC' ? ('asc' as const) : ('desc' as const) }
        : undefined;
    watch(
        [pageNum, pageSize, keyword, active, sort],
        () => {
            if (tab)
                tab.list = {
                    pageNum: pageNum.value,
                    pageSize: pageSize.value,
                    keyword: keyword.value,
                    active: active.value ?? '',
                    sort: sort.value,
                };
        },
        { flush: 'sync' }
    );
    let requestId = 0;
    async function list() {
        const currentRequest = ++requestId;
        busy.value = true;
        try {
            const r = await options.api.getAll({
                Keyword: keyword.value,
                IsActive: active.value,
                Sorting: sort.value,
                SkipCount: (pageNum.value - 1) * pageSize.value,
                MaxResultCount: pageSize.value,
            });
            if (currentRequest !== requestId) return;
            rows.value = r.items || [];
            total.value = r.totalCount || 0;
        } finally {
            if (currentRequest === requestId) busy.value = false;
        }
    }
    function search() {
        pageNum.value = 1;
        return list();
    }
    function sorting({ field, order }: { field: string; order: 'asc' | 'desc' | '' | null }) {
        sort.value = order ? `${field} ${order === 'asc' ? 'ASC' : 'DESC'}` : '';
        return search();
    }
    function clearFilters() {
        keyword.value = '';
        active.value = '';
        return search();
    }
    async function remove(row: any) {
        try {
            await ElMessageBox.confirm(
                t(options.warningKey, '确定删除 {0} 吗？', row.fullName || row.displayName || row.name || row.userName),
                t('Delete', '删除'),
                { type: 'warning' }
            );
            await options.api.delete(row.id);
            ElMessage.success(t('SuccessfullyDeleted', '删除成功'));
            await list();
        } catch (e) {
            if (e !== 'cancel' && e !== 'close') throw e;
        }
    }
    onMounted(list);
    return {
        busy,
        rows,
        total,
        pageNum,
        pageSize,
        keyword,
        active,
        list,
        search,
        defaultSort,
        sorting,
        clearFilters,
        remove,
        t,
    };
}
