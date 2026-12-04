<script setup lang="ts">
import { ref, watch } from 'vue';
import { t } from '../../api';
import dayjs from 'dayjs';
import { money } from '../../api/procurement';
import { purchaseInquiries, supplierQuotes, type Quote } from '../../api/procurement-workflow';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';

const props = defineProps<{ revisionId: number | null; supplier?: boolean }>();
const emit = defineEmits<{ close: [] }>();
const versions = ref<Quote[]>([]);
const loading = ref(false);
const fields: { key: keyof Quote; label: string; format?: (value: any) => string }[] = [
    { key: 'unit', label: 'QuoteUnit' },
    { key: 'netPrice', label: 'NetUnitPrice' },
    { key: 'taxRate', label: 'TaxRate', format: (value) => `${value}%` },
    { key: 'freight', label: 'Freight', format: money },
    { key: 'scope', label: 'ProcessingScope' },
    { key: 'deliveryDate', label: 'DeliveryDate', format: (value) => dayjs(value).format('YYYY-MM-DD') },
    { key: 'validUntil', label: 'QuoteValidityPeriod', format: (value) => dayjs(value).format('YYYY-MM-DD HH:mm') },
    { key: 'notes', label: 'Notes' },
    {
        key: 'attachments',
        label: 'Attachments',
        format: (value) => value.map((file: { fileName: string }) => file.fileName).join('、'),
    },
];
function value(field: (typeof fields)[number], quote?: Quote) {
    const raw = quote?.[field.key];
    return raw === null || raw === undefined || raw === ''
        ? '—'
        : field.format
          ? field.format(raw) || '—'
          : String(raw);
}
function differences(index: number) {
    const current = versions.value[index];
    const previous = versions.value[index + 1];
    if (current.isWithdrawn) return [{ label: t('QuoteStatus'), before: t('Submitted'), after: t('Withdrawn') }];
    return fields
        .filter(
            (field) =>
                !previous ||
                (field.key === 'attachments'
                    ? JSON.stringify(current.attachments.map((file) => file.id)) !==
                      JSON.stringify(previous.attachments.map((file) => file.id))
                    : value(field, current) !== value(field, previous))
        )
        .map((field) => ({
            label:
                field.key === 'attachments' && previous && value(field, current) === value(field, previous)
                    ? t('AttachmentReuploaded')
                    : t(field.label),
            before: previous ? value(field, previous) : '—',
            after: value(field, current),
        }));
}
watch(
    () => props.revisionId,
    async (id) => {
        versions.value = [];
        if (!id) return;
        loading.value = true;
        try {
            versions.value = await (props.supplier ? supplierQuotes : purchaseInquiries).versions(id);
        } finally {
            loading.value = false;
        }
    }
);
</script>
<template>
    <el-drawer :model-value="revisionId !== null" :title="t('QuoteVersionsAndChanges')" size="min(760px, 94vw)" @close="emit('close')">
        <div v-loading="loading">
            <el-timeline v-if="versions.length">
                <el-timeline-item
                    v-for="(quote, index) in versions"
                    :key="quote.id"
                    :timestamp="dayjs(quote.submittedAt).format('YYYY-MM-DD HH:mm:ss')">
                    <div class="version-heading">
                        <strong>{{ quote.quoteNumber }} · V{{ quote.version }} · {{ quote.isWithdrawn ? t('WithdrawQuote') : t('SubmitQuote') }}</strong>
                        <span>{{ quote.submittedByName }}</span>
                    </div>
                    <p v-if="!quote.isWithdrawn" class="total">{{ t('DeliveredTotalIncludingTax') }} {{ money(quote.deliveredTotal) }}</p>
                    <el-table :data="differences(index)" size="small" border>
                        <el-table-column prop="label" :label="t('ChangeContent')" width="130" />
                        <el-table-column prop="before" :label="t('PreviousVersion')" min-width="190" show-overflow-tooltip />
                        <el-table-column prop="after" :label="t('CurrentVersion')" min-width="190" show-overflow-tooltip />
                    </el-table>
                    <div v-if="quote.attachments.length" class="files">
                        <ProcurementAttachment
                            v-for="file in quote.attachments"
                            :key="file.id"
                            :file="file"
                            :supplier="supplier" />
                    </div>
                </el-timeline-item>
            </el-timeline>
            <el-empty v-else-if="!loading" :description="t('NoQuoteVersions')" />
        </div>
    </el-drawer>
</template>
<style scoped>
.version-heading {
    display: flex;
    align-items: center;
    gap: 12px;
    margin-bottom: 8px;
}
.version-heading span {
    color: var(--app-muted);
    font-size: 12px;
}
.total {
    margin: 0 0 8px;
    color: var(--app-accent);
    font-weight: 600;
}
.files {
    margin-top: 8px;
}
</style>
