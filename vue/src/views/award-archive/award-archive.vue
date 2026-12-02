<script setup lang="ts">
import { ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import dayjs from 'dayjs';
import { VxeTable, VxeColumn } from 'vxe-table';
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
                明细 {{ line }}
            </el-tag>
            <el-input
                v-model="keyword"
                clearable
                placeholder="询价单号或主题"
                style="width: 210px"
                @keyup.enter="search"
                @clear="search" />
            <el-button :loading="loading" @click="search">搜索</el-button>
            <el-button @click="load">刷新</el-button>
        </template>
        <VxeTable
            border
            size="small"
            v-loading="loading"
            :data="rows"
            :empty-text="failed ? '定标记录加载失败' : '暂无定标记录'">
            <RowNumber />
            <VxeColumn title="询价单号" min-width="245">
                <template #default="{ row }">
                    <router-link :to="{ name: 'purchase-inquiries', query: { id: row.inquiryId } }">
                        {{ row.inquiryNumber }}
                    </router-link>
                </template>
            </VxeColumn>
            <VxeColumn field="productName" title="产品" min-width="120" />
            <VxeColumn field="supplierName" title="中选厂商" min-width="150" />
            <VxeColumn field="version" title="版本" width="85" />
            <VxeColumn field="scope" title="加工范围" min-width="110" />
            <VxeColumn title="含税到厂金额" min-width="145">
                <template #default="{ row }">{{ money(row.deliveredTotal) }}</template>
            </VxeColumn>
            <VxeColumn field="decision.reason" title="定标理由" min-width="155" show-overflow />
            <VxeColumn title="经办人" min-width="100">
                <template #default="{ row }">{{ row.awardedByName || row.decision.awardedByUserId }}</template>
            </VxeColumn>
            <VxeColumn title="定标时间" min-width="145">
                <template #default="{ row }">{{ dayjs(row.decision.awardedAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn title="接单状态" width="100">
                <template #default="{ row }">
                    <el-tag size="small" :type="row.decision.acceptedAt ? 'success' : 'info'">
                        {{ row.decision.acceptedAt ? '已接单' : '待确认' }}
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
