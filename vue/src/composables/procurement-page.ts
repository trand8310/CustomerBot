import { onActivated, ref, shallowRef } from 'vue';
import type { InquiryQuery, Page } from '../api/procurement-workflow';
import { usePreferencesStore } from '../store/preferences';

export function useProcurementPage<T>(
    fetchPage: (query: InquiryQuery) => Promise<Page<T>>,
    filters: () => Partial<InquiryQuery> = () => ({})
) {
    const rows = shallowRef<T[]>([]);
    const page = ref(1);
    const total = ref(0);
    const keyword = ref('');
    const loading = ref(false);
    const failed = ref(false);
    const pageSize = usePreferencesStore().pageSize;
    let requestId = 0;
    async function load() {
        const id = ++requestId;
        loading.value = true;
        failed.value = false;
        try {
            const result = await fetchPage({
                SkipCount: (page.value - 1) * pageSize,
                MaxResultCount: pageSize,
                Keyword: keyword.value.trim(),
                ...filters(),
            });
            if (id !== requestId) return;
            rows.value = result.items;
            total.value = result.totalCount;
        } catch {
            if (id !== requestId) return;
            rows.value = [];
            total.value = 0;
            failed.value = true;
        } finally {
            if (id === requestId) loading.value = false;
        }
    }
    function search() {
        page.value = 1;
        return load();
    }
    onActivated(load);
    return { rows, page, total, keyword, loading, failed, pageSize, load, search };
}
