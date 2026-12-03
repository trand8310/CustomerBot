<script setup lang="ts">
import dayjs from 'dayjs';
import { onDeactivated, ref, shallowRef } from 'vue';
import { VxeColumn, VxeTable } from 'vxe-table';
import { money } from '../../api/procurement';
import { supplierQuotes, purchaseInquiries, type Quote } from '../../api/procurement-workflow';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
import RowNumber from '../procurement-panel/row-number.vue';
import QuoteVersionHistory from '../quote-version-history/quote-version-history.vue';
const props = defineProps<{ offers: Quote[]; supplier?: boolean; emptyText?: string }>();
const attachmentQuote = shallowRef<Quote>();
const sheet = shallowRef<Quote[]>([]);
const sheetQuote = shallowRef<Quote>();
async function openSheet(row: Quote) {
    sheet.value = [];
    sheetQuote.value = row;
    try {
        const items = await (props.supplier ? supplierQuotes : purchaseInquiries).sheet(row.id);
        if (sheetQuote.value?.id === row.id) sheet.value = items;
    } catch {
        if (sheetQuote.value?.id === row.id) sheetQuote.value = undefined;
    }
}
onDeactivated(() => {
    sheetQuote.value = undefined;
    attachmentQuote.value = undefined;
});
const selectedRevision = ref<number | null>(null);
</script>
<template>
    <QuoteVersionHistory :revision-id="selectedRevision" :supplier="supplier" @close="selectedRevision = null" />
    <VxeTable border size="small" :data="offers" :empty-text="emptyText || '暂无报价记录'">
        <RowNumber />
        <VxeColumn field="inquiryNumber" title="询价单号" min-width="250" show-overflow />
        <VxeColumn title="报价单号 / 版本" min-width="210" show-overflow>
            <template #default="{ row }">
                <el-button link type="primary" @click="openSheet(row)">
                    {{ row.quoteNumber }} · V{{ row.version }}
                </el-button>
            </template>
        </VxeColumn>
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
        <VxeColumn field="submittedByName" title="操作人" min-width="105" />
        <VxeColumn title="操作时间" min-width="140">
            <template #default="{ row }">{{ dayjs(row.submittedAt).format('YYYY-MM-DD HH:mm') }}</template>
        </VxeColumn>
        <VxeColumn title="有效至" min-width="135">
            <template #default="{ row }">
                {{ row.validUntil ? dayjs(row.validUntil).format('YYYY-MM-DD') : '—' }}
            </template>
        </VxeColumn>
        <VxeColumn title="附件" width="110">
            <template #default="{ row }">
                <el-button v-if="row.attachments?.length" link type="primary" @click="attachmentQuote = row">
                    <i class="fa-solid fa-paperclip attachment-icon" aria-hidden="true"></i>
                    {{ row.attachments.length }} 个附件
                </el-button>
                <span v-else>—</span>
            </template>
        </VxeColumn>
        <VxeColumn title="版本记录" width="100">
            <template #default="{ row }">
                <el-button link type="primary" @click="selectedRevision = row.id">查看变更</el-button>
            </template>
        </VxeColumn>
    </VxeTable>
    <el-dialog
        :model-value="!!sheetQuote"
        title="整份报价"
        width="min(760px, 94vw)"
        append-to-body
        @update:model-value="sheetQuote = undefined">
        <template v-if="sheetQuote">
            <p>{{ sheetQuote.quoteNumber }} · V{{ sheetQuote.version }} · {{ sheetQuote.supplierName }}</p>
            <el-table :data="sheet" v-loading="!sheet.length">
                <el-table-column prop="productName" label="产品" min-width="130" />
                <el-table-column label="未税单价" min-width="110">
                    <template #default="{ row }">
                        {{ row.isWithdrawn ? '—' : row.netPrice + ' 元/' + row.unit }}
                    </template>
                </el-table-column>
                <el-table-column label="交货日期" min-width="110">
                    <template #default="{ row }">{{ row.deliveryDate?.slice(0, 10) || '—' }}</template>
                </el-table-column>
                <el-table-column label="含税到厂金额" min-width="130">
                    <template #default="{ row }">{{ row.isWithdrawn ? '—' : money(row.deliveredTotal) }}</template>
                </el-table-column>
            </el-table>
            <p v-if="sheet.length && !sheetQuote.isWithdrawn">
                {{ sheet.length }} 项产品 · 合计
                {{ money(sheet.reduce((sum, row) => sum + (row.deliveredTotal ?? 0), 0)) }}
            </p>
        </template>
    </el-dialog>
    <el-dialog
        :model-value="!!attachmentQuote"
        title="报价附件"
        width="min(520px, 94vw)"
        append-to-body
        @update:model-value="attachmentQuote = undefined">
        <template v-if="attachmentQuote">
            <p class="quote-context">
                {{ attachmentQuote.inquiryNumber }} · {{ attachmentQuote.productName }} · 版本
                {{ attachmentQuote.version }}
            </p>
            <ul class="attachment-list">
                <li v-for="file in attachmentQuote.attachments" :key="file.id">
                    <ProcurementAttachment :file="file" :supplier="supplier" show-action />
                </li>
            </ul>
        </template>
    </el-dialog>
</template>

<style scoped>
.attachment-icon {
    margin-inline-end: 5px;
}
.quote-context {
    margin: 0 0 12px;
    color: var(--app-muted);
    overflow-wrap: anywhere;
}
.attachment-list {
    display: grid;
    gap: 6px;
    margin: 0;
    padding: 0;
    list-style: none;
}
.attachment-list :deep(.attachment-file span) {
    flex: 1;
}
</style>
