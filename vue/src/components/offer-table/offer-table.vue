<script setup lang="ts">
import dayjs from 'dayjs';
import { t } from '../../api';
import { onDeactivated, ref, shallowRef } from 'vue';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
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
    <VxeTable border size="small" :data="offers" :empty-text="emptyText || t('NoQuoteRecords')">
        <RowNumber />
        <VxeColumn field="inquiryNumber" :title="t('InquiryNumber')" min-width="250" show-overflow />
        <VxeColumn :title="t('QuoteNumberAndVersion')" min-width="210" show-overflow>
            <template #default="{ row }">
                <el-button link type="primary" @click="openSheet(row)">
                    {{ row.quoteNumber }} · V{{ row.version }}
                </el-button>
            </template>
        </VxeColumn>
        <VxeColumn field="productName" :title="t('Product')" min-width="120" />
        <VxeColumn v-if="!supplier" field="supplierName" :title="t('Supplier')" min-width="145" />
        <VxeColumn :title="t('Status')" width="95">
            <template #default="{ row }">{{ row.isWithdrawn ? t('Withdrawn') : t('Submitted') }}</template>
        </VxeColumn>
        <VxeColumn :title="t('NetUnitPrice')" min-width="115">
            <template #default="{ row }">{{ row.isWithdrawn ? '—' : t('NetPricePerUnit', undefined, row.netPrice, row.unit) }}</template>
        </VxeColumn>
        <VxeColumn field="scope" :title="t('ProcessingScope')" min-width="110" />
        <VxeColumn :title="t('DeliveredTotalIncludingTax')" min-width="145">
            <template #default="{ row }">{{ row.isWithdrawn ? '—' : money(row.deliveredTotal) }}</template>
        </VxeColumn>
        <VxeColumn field="submittedByName" :title="t('OperatedBy')" min-width="105" />
        <VxeColumn :title="t('OperationTime')" min-width="140">
            <template #default="{ row }">{{ dayjs(row.submittedAt).format('YYYY-MM-DD HH:mm') }}</template>
        </VxeColumn>
        <VxeColumn :title="t('ValidUntil')" min-width="135">
            <template #default="{ row }">
                {{ row.validUntil ? dayjs(row.validUntil).format('YYYY-MM-DD') : '—' }}
            </template>
        </VxeColumn>
        <VxeColumn :title="t('Attachments')" width="110">
            <template #default="{ row }">
                <el-button v-if="row.attachments?.length" link type="primary" @click="attachmentQuote = row">
                    <i class="fa-solid fa-paperclip attachment-icon" aria-hidden="true"></i>
                    {{ t('AttachmentCount', undefined, row.attachments.length) }}
                </el-button>
                <span v-else>—</span>
            </template>
        </VxeColumn>
        <VxeColumn :title="t('VersionHistory')" width="100">
            <template #default="{ row }">
                <el-button link type="primary" @click="selectedRevision = row.id">{{ t('ViewChanges') }}</el-button>
            </template>
        </VxeColumn>
    </VxeTable>
    <el-dialog
        :model-value="!!sheetQuote"
        :title="t('FullQuote')"
        width="min(760px, 94vw)"
        append-to-body
        @update:model-value="sheetQuote = undefined">
        <template v-if="sheetQuote">
            <p>{{ sheetQuote.quoteNumber }} · V{{ sheetQuote.version }} · {{ sheetQuote.supplierName }}</p>
            <el-table :data="sheet" v-loading="!sheet.length">
                <el-table-column prop="productName" :label="t('Product')" min-width="130" />
                <el-table-column :label="t('NetUnitPrice')" min-width="110">
                    <template #default="{ row }">
                        {{ row.isWithdrawn ? '—' : t('NetPricePerUnit', undefined, row.netPrice, row.unit) }}
                    </template>
                </el-table-column>
                <el-table-column :label="t('DeliveryDate')" min-width="110">
                    <template #default="{ row }">{{ row.deliveryDate?.slice(0, 10) || '—' }}</template>
                </el-table-column>
                <el-table-column :label="t('DeliveredTotalIncludingTax')" min-width="130">
                    <template #default="{ row }">{{ row.isWithdrawn ? '—' : money(row.deliveredTotal) }}</template>
                </el-table-column>
            </el-table>
            <p v-if="sheet.length && !sheetQuote.isWithdrawn">
                {{ t('QuoteSheetTotal', undefined, sheet.length, money(sheet.reduce((sum, row) => sum + (row.deliveredTotal ?? 0), 0))) }}
            </p>
        </template>
    </el-dialog>
    <el-dialog
        :model-value="!!attachmentQuote"
        :title="t('QuoteAttachments')"
        width="min(520px, 94vw)"
        append-to-body
        @update:model-value="attachmentQuote = undefined">
        <template v-if="attachmentQuote">
            <p class="quote-context">
                {{ attachmentQuote.inquiryNumber }} · {{ attachmentQuote.productName }} · {{ t('Version') }}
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
