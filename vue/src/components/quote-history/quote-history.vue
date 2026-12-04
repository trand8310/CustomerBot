<script setup lang="ts">
import { onActivated, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import { permitted, state, t } from '../../api';
import { getSuppliers } from '../../api/catalog';
import type { Supplier } from '../../api/procurement';
import { purchaseInquiries, supplierQuotes } from '../../api/procurement-workflow';
import { useProcurementPage } from '../../composables/procurement-page';
import OfferTable from '../offer-table/offer-table.vue';
import ProcurementPanel from '../procurement-panel/procurement-panel.vue';

const props = defineProps<{ supplier?: boolean }>();
const route = useRoute();
const suppliers = ref<Supplier[]>([]);
const supplierId = ref<number>();
const filterLine = ref<number>();
const { rows, page, total, keyword, loading, failed, pageSize, load, search } = useProcurementPage(
    (query) =>
        props.supplier
            ? state.supplierAccess
                ? supplierQuotes.history(query)
                : Promise.resolve({ items: [], totalCount: 0 })
            : purchaseInquiries.quotes(query),
    () => (props.supplier ? {} : { LineId: filterLine.value, SupplierId: supplierId.value })
);
watch(
    () => (route.name === 'offer-history' ? route.query.line : undefined),
    (value) => {
        if (props.supplier || route.name !== 'offer-history') return;
        filterLine.value = Number(value) || undefined;
        void search();
    },
    { immediate: true }
);
onActivated(async () => {
    if (!props.supplier && permitted('Pages.Administration.Suppliers')) suppliers.value = await getSuppliers().catch(() => []);
});
</script>
<template>
    <ProcurementPanel>
        <template #actions>
            <el-tag
                v-if="filterLine"
                closable
                @close="
                    filterLine = undefined;
                    search();
                ">
                {{ t('InquiryLine', undefined, filterLine) }}
            </el-tag>
            <el-input
                v-model="keyword"
                clearable
                :placeholder="t('SearchInquiryOrQuoteNumberOrSubject')"
                style="width: 210px"
                @keyup.enter="search"
                @clear="search" />
            <el-select
                v-if="suppliers.length"
                v-model="supplierId"
                clearable
                filterable
                :placeholder="t('AllSuppliers')"
                style="width: 180px"
                @change="search">
                <el-option v-for="s in suppliers" :key="s.id" :label="s.name" :value="Number(s.id)" />
            </el-select>
            <el-button :loading="loading" @click="search">{{ t('Search') }}</el-button>
            <el-button @click="load">{{ t('Refresh') }}</el-button>
        </template>
        <el-alert
            v-if="supplier && !state.supplierAccess"
            :title="t('SupplierNotLinked')"
            :closable="false"
            type="info" />
        <div v-else v-loading="loading" class="offer-table-loading">
            <OfferTable
                :offers="rows"
                :supplier="supplier"
                :empty-text="failed ? t('QuoteRecordsLoadFailed') : undefined" />
        </div>
        <el-pagination
            v-if="total"
            class="pager"
            v-model:current-page="page"
            :page-size="pageSize"
            :total="total"
            layout="total, prev, pager, next"
            @current-change="load" />
    </ProcurementPanel>
</template>
<style scoped>
.offer-table-loading {
    min-width: 0;
    width: 100%;
}
.pager {
    justify-content: flex-end;
    margin-top: 14px;
}
</style>
