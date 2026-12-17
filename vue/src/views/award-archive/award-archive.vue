<script setup lang="ts">
import { ref, watch } from 'vue';
import { t } from '../../api';
import { useRoute } from 'vue-router';
import dayjs from 'dayjs';
import { VxeTable, VxeColumn } from '../../plugins/vxe-table';
import { money } from '../../api/procurement';
import { purchaseInquiries } from '../../api/procurement-workflow';
import { useProcurementPage } from '../../composables/procurement-page';
import ProcurementPanel from '../../components/procurement-panel/procurement-panel.vue';
import RowNumber from '../../components/procurement-panel/row-number.vue';

const route = useRoute();
const line = ref<number>();
const { rows, page, total, keyword, loading, failed, pageSize, load, search } = useProcurementPage(
    purchaseInquiries.awards,
    () => ({ LineId: line.value })
);
watch(
    () => (route.name === 'award-archive' ? route.query.line : undefined),
    (value) => {
        if (route.name !== 'award-archive') return;
        line.value = Number(value) || undefined;
        void search();
    },
    { immediate: true }
);
</script>
<template>
    <ProcurementPanel>
        <template #actions>
            <el-tag
                v-if="line"
                closable
                @close="
                    line = undefined;
                    search();
                ">
                {{ t('InquiryLine', undefined, line) }}
            </el-tag>
            <el-input
                v-model="keyword"
                clearable
                :placeholder="t('SearchInquiryNumberOrSubject')"
                style="width: 210px"
                @keyup.enter="search"
                @clear="search" />
            <el-button :loading="loading" @click="search">{{ t('Search') }}</el-button>
            <el-button @click="load">{{ t('Refresh') }}</el-button>
        </template>
        <VxeTable
            border
            size="small"
            v-loading="loading"
            :data="rows"
            :empty-text="failed ? t('AwardRecordsLoadFailed') : t('NoAwardRecords')">
            <RowNumber />
            <VxeColumn :title="t('InquiryNumber')" min-width="245">
                <template #default="{ row }">
                    <router-link :to="{ name: 'purchase-inquiries', query: { id: row.inquiryId } }">
                        {{ row.inquiryNumber }}
                    </router-link>
                </template>
            </VxeColumn>
            <VxeColumn field="productName" :title="t('Product')" min-width="120" />
            <VxeColumn field="supplierName" :title="t('SelectedSupplier')" min-width="150" />
            <VxeColumn field="version" :title="t('Version')" width="85" />
            <VxeColumn field="scope" :title="t('ProcessingScope')" min-width="110" />
            <VxeColumn :title="t('DeliveredTotalIncludingTax')" min-width="145">
                <template #default="{ row }">{{ money(row.deliveredTotal) }}</template>
            </VxeColumn>
            <VxeColumn field="decision.reason" :title="t('AwardReason')" min-width="155" show-overflow />
            <VxeColumn :title="t('AwardedBy')" min-width="100">
                <template #default="{ row }">{{ row.awardedByName || row.decision.awardedByUserId }}</template>
            </VxeColumn>
            <VxeColumn :title="t('AwardTime')" min-width="145">
                <template #default="{ row }">{{ dayjs(row.decision.awardedAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn :title="t('OrderAcceptanceStatus')" width="100">
                <template #default="{ row }">
                    <el-tag size="small" :type="row.decision.acceptedAt ? 'success' : 'info'">
                        {{ row.decision.acceptedAt ? t('Accepted') : t('PendingConfirmation') }}
                    </el-tag>
                </template>
            </VxeColumn>
        </VxeTable>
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
.pager {
    justify-content: flex-end;
    margin-top: 14px;
}
</style>
