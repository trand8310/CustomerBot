<script setup lang="ts">
import { ref, watch } from 'vue';
import dayjs from 'dayjs';
import { money } from '../../api/procurement';
import { purchaseInquiries, supplierQuotes, type Quote } from '../../api/procurement-workflow';
import { downloadProcurementAttachment } from '../../composables/procurement-files';

const props = defineProps<{ revisionId: number | null; supplier?: boolean }>();
const emit = defineEmits<{ close: [] }>();
const versions = ref<Quote[]>([]);
const loading = ref(false);
const fields: { key: keyof Quote; label: string; format?: (value: any) => string }[] = [
    { key: 'unit', label: '报价单位' },
    { key: 'netPrice', label: '未税单价' },
    { key: 'taxRate', label: '税率', format: (value) => `${value}%` },
    { key: 'freight', label: '运费', format: money },
    { key: 'scope', label: '加工范围' },
    { key: 'deliveryDate', label: '交货日期', format: (value) => dayjs(value).format('YYYY-MM-DD') },
    { key: 'validUntil', label: '报价有效期', format: (value) => dayjs(value).format('YYYY-MM-DD HH:mm') },
    { key: 'notes', label: '备注' },
    {
        key: 'attachments',
        label: '附件',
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
    if (current.isWithdrawn) return [{ label: '报价状态', before: '已提交', after: '已撤回' }];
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
                    ? '附件（重新上传）'
                    : field.label,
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
    <el-drawer :model-value="revisionId !== null" title="报价版本与变更" size="min(760px, 94vw)" @close="emit('close')">
        <div v-loading="loading">
            <el-timeline v-if="versions.length">
                <el-timeline-item
                    v-for="(quote, index) in versions"
                    :key="quote.id"
                    :timestamp="dayjs(quote.submittedAt).format('YYYY-MM-DD HH:mm:ss')">
                    <div class="version-heading">
                        <strong>v{{ quote.version }} · {{ quote.isWithdrawn ? '撤回报价' : '提交报价' }}</strong>
                        <span>{{ quote.submittedByName }}</span>
                    </div>
                    <p v-if="!quote.isWithdrawn" class="total">含税到厂金额 {{ money(quote.deliveredTotal) }}</p>
                    <el-table :data="differences(index)" size="small" border>
                        <el-table-column prop="label" label="变更内容" width="130" />
                        <el-table-column prop="before" label="上一版本" min-width="190" show-overflow-tooltip />
                        <el-table-column prop="after" label="当前版本" min-width="190" show-overflow-tooltip />
                    </el-table>
                    <div v-if="quote.attachments.length" class="files">
                        <el-button
                            v-for="file in quote.attachments"
                            :key="file.id"
                            link
                            type="primary"
                            @click="downloadProcurementAttachment(file.id, supplier)">
                            {{ file.fileName }}
                        </el-button>
                    </div>
                </el-timeline-item>
            </el-timeline>
            <el-empty v-else-if="!loading" description="暂无报价版本" />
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
