<script setup lang="ts">
import dayjs from 'dayjs';
import { ref } from 'vue';
import { VxeColumn, VxeTable } from 'vxe-table';
import { money } from '../../api/procurement';
import type { Quote } from '../../api/procurement-workflow';
import { downloadProcurementAttachment } from '../../composables/procurement-files';
import RowNumber from '../procurement-panel/row-number.vue';
import QuoteVersionHistory from '../quote-version-history/quote-version-history.vue';
defineProps<{ offers: Quote[]; supplier?: boolean; emptyText?: string }>();
const selectedRevision = ref<number | null>(null);
</script>
<template>
    <QuoteVersionHistory :revision-id="selectedRevision" :supplier="supplier" @close="selectedRevision = null" />
    <VxeTable border size="small" :data="offers" :empty-text="emptyText || '暂无报价记录'">
        <RowNumber />
        <VxeColumn field="inquiryNumber" title="询价单号" min-width="250" show-overflow />
        <VxeColumn field="productName" title="产品" min-width="120" />
        <VxeColumn v-if="!supplier" field="supplierName" title="厂商" min-width="145" />
        <VxeColumn title="状态" width="95">
            <template #default="{ row }">{{ row.isWithdrawn ? '已撤回' : '已提交' }}</template>
        </VxeColumn>
        <VxeColumn title="未税单价" min-width="115">
            <template #default="{ row }">{{ row.isWithdrawn ? '—' : row.netPrice + ' 元/' + row.unit }}</template>
        </VxeColumn>
        <VxeColumn field="scope" title="加工范围" min-width="110" />
        <VxeColumn title="含税到厂金额" min-width="145">
            <template #default="{ row }">{{ row.isWithdrawn ? '—' : money(row.deliveredTotal) }}</template>
        </VxeColumn>
        <VxeColumn field="version" title="版本" width="75" />
        <VxeColumn field="submittedByName" title="操作人" min-width="105" />
        <VxeColumn title="操作时间" min-width="140">
            <template #default="{ row }">{{ dayjs(row.submittedAt).format('YYYY-MM-DD HH:mm') }}</template>
        </VxeColumn>
        <VxeColumn title="有效至" min-width="135">
            <template #default="{ row }">
                {{ row.validUntil ? dayjs(row.validUntil).format('YYYY-MM-DD') : '—' }}
            </template>
        </VxeColumn>
        <VxeColumn title="附件" min-width="125">
            <template #default="{ row }">
                <el-button
                    v-for="file in row.attachments"
                    :key="file.id"
                    link
                    type="primary"
                    @click="downloadProcurementAttachment(file.id, supplier)">
                    {{ file.fileName }}
                </el-button>
            </template>
        </VxeColumn>
        <VxeColumn title="版本记录" width="100">
            <template #default="{ row }">
                <el-button link type="primary" @click="selectedRevision = row.id">查看变更</el-button>
            </template>
        </VxeColumn>
    </VxeTable>
</template>
