<script setup lang="ts">
import { computed, ref } from 'vue';
import { ElMessage } from 'element-plus';
import dayjs from 'dayjs';
import { createQuoteLineDraft, type QuoteLineDraft } from './quote-line-draft';
import InquiryRequirements from './inquiry-requirements.vue';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
import { units, scopes, money, type Unit } from '../../api/procurement';
import {
    getProcurementAttachment,
    supplierQuotes,
    type Inquiry,
    type InquiryLine,
    type QuoteDraft,
} from '../../api/procurement-workflow';
import { selectProcurementFiles, encodeProcurementFiles } from '../../composables/procurement-files';

const props = defineProps<{ line: InquiryLine; inquiry: Inquiry; grouped?: boolean; draft?: QuoteLineDraft }>();
const emit = defineEmits<{ submitted: [] }>();
const prior = props.line.invitations[0]?.quote;
const form = ref(props.draft ?? createQuoteLineDraft(props.line));
const retainedFiles = ref([...((prior?.isWithdrawn ? [] : prior?.attachments) ?? [])]);
const files = ref<File[]>([]);
const fileCount = computed(() => retainedFiles.value.length + files.value.length);
const fileInput = ref<HTMLInputElement>();
function addFiles(event: Event) {
    const selected = selectProcurementFiles(event);
    (event.target as HTMLInputElement).value = '';
    if (fileCount.value + selected.length > 3) {
        ElMessage.warning('报价附件最多 3 个，请先移除不需要的文件。');
        return;
    }
    files.value.push(...selected);
}
const saving = ref(false);
const total = computed(() => {
    const { unit, quantity, kgPerPiece } = props.line;
    const mass = (value: Unit) => (value === '吨' ? 1000 : value === 'kg' ? 1 : kgPerPiece);
    const source = mass(unit),
        target = mass(form.value.unit);
    const count = unit === form.value.unit ? quantity : source && target ? (quantity * source) / target : null;
    return count === null ? null : count * form.value.netPrice * (1 + form.value.tax / 100) + form.value.freight;
});
async function prepare(): Promise<QuoteDraft | undefined> {
    const f = form.value;
    if (
        !(f.netPrice > 0) ||
        !(f.tax >= 0 && f.tax <= 100) ||
        !(f.freight >= 0) ||
        !f.delivery ||
        !f.validUntil ||
        !dayjs(f.validUntil).endOf('day').isAfter(dayjs()) ||
        total.value === null
    ) {
        ElMessage.warning(`请核对「${props.line.productName}」的报价、单位换算、交期和报价有效期。`);
        return;
    }
    const retained = await Promise.all(
        retainedFiles.value.map(async ({ id }) => {
            const { fileName, contentBase64 } = await getProcurementAttachment(id, true);
            return { fileName, contentBase64 };
        })
    );
    return {
        lineId: props.line.id,
        expectedVersion: prior?.version ?? 0,
        unit: f.unit,
        scope: f.scope,
        netPrice: f.netPrice,
        taxRate: f.tax,
        freight: f.freight,
        deliveryDate: f.delivery,
        validUntil: dayjs(f.validUntil).endOf('day').toISOString(),
        notes: f.notes,
        attachments: [
            ...retained,
            ...(await encodeProcurementFiles(files.value).catch((error) => {
                ElMessage.error(error.message);
                throw error;
            })),
        ],
    };
}
defineExpose({ lineId: props.line.id, prepare, total });
async function submit() {
    if (saving.value || props.grouped) return;
    saving.value = true;
    try {
        const draft = await prepare();
        if (!draft) return;
        const submitted = await supplierQuotes.submit(draft);
        ElMessage.success(`报价已提交：${submitted.quoteNumber} · V${submitted.version}`);
        emit('submitted');
    } catch {
        // The API client reports stale quote versions and other errors.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <form class="business-form" novalidate @submit.prevent="submit">
        <InquiryRequirements v-if="!grouped" :inquiry="inquiry" :line="line" />
        <h3>报价条件</h3>
        <p v-if="prior?.quoteNumber">报价单号 {{ prior.quoteNumber }} · V{{ prior.version }}</p>
        <div class="fields">
            <label class="field">
                <span class="field-caption">加工范围</span>
                <el-select v-model="form.scope"><el-option v-for="s in scopes" :key="s" :value="s" /></el-select>
            </label>
            <label class="field">
                <span class="field-caption">原始计价单位</span>
                <el-select v-model="form.unit"><el-option v-for="u in units" :key="u" :value="u" /></el-select>
            </label>
        </div>
        <h3>价格与税费</h3>
        <div class="fields">
            <label v-if="!grouped" class="field">
                <span class="field-caption">未税单价（元）</span>
                <el-input-number v-model="form.netPrice" :min="0" :precision="4" />
            </label>
            <label class="field">
                <span class="field-caption">税率（%）</span>
                <el-input-number v-model="form.tax" :min="0" :max="100" :precision="2" />
            </label>
            <label class="field">
                <span class="field-caption">本明细含税运费（元）</span>
                <el-input-number v-model="form.freight" :min="0" :precision="2" />
            </label>
        </div>
        <h3>{{ grouped ? '报价备注' : '交付与备注' }}</h3>
        <div class="fields">
            <label v-if="!grouped" class="field">
                <span class="field-caption">交货日期</span>
                <el-date-picker v-model="form.delivery" type="date" value-format="YYYY-MM-DD" />
            </label>
            <label v-if="!grouped" class="field">
                <span class="field-caption">报价有效至</span>
                <el-date-picker v-model="form.validUntil" type="date" value-format="YYYY-MM-DD" />
            </label>
            <label class="field offer-notes">
                <span class="field-caption">报价备注</span>
                <el-input v-model="form.notes" type="textarea" maxlength="1000" />
            </label>
        </div>
        <section class="offer-attachments" :aria-labelledby="`quote-attachments-${line.id}`">
            <div class="file-picker">
                <h3 :id="`quote-attachments-${line.id}`">报价附件</h3>
                <span>{{ fileCount }} / 3 个，每个不超过 1 MB</span>
                <input ref="fileInput" hidden type="file" multiple aria-label="选择报价附件" @change="addFiles" />
                <button type="button" :disabled="saving || fileCount >= 3" @click="fileInput?.click()">
                    <i class="fa-solid fa-paperclip" aria-hidden="true"></i>
                    添加附件
                </button>
            </div>
            <ul v-if="fileCount" class="offer-files">
                <li v-for="(file, index) in retainedFiles" :key="file.id">
                    <ProcurementAttachment :file="file" supplier show-action />
                    <button
                        type="button"
                        :disabled="saving"
                        :aria-label="'移除 ' + file.fileName"
                        @click="retainedFiles.splice(index, 1)">
                        移除
                    </button>
                </li>
                <li v-for="(file, index) in files" :key="index + file.name">
                    <ProcurementAttachment :file="file" show-action />
                    <button
                        type="button"
                        :disabled="saving"
                        :aria-label="'移除 ' + file.name"
                        @click="files.splice(index, 1)">
                        移除
                    </button>
                </li>
            </ul>
        </section>
        <p v-if="!grouped" class="quote-total">
            需求 {{ line.quantity }} {{ line.unit }} · 含税到厂金额
            <strong>{{ money(total) }}</strong>
        </p>
        <div v-if="!grouped" class="form-actions">
            <el-button type="primary" native-type="submit" :loading="saving">提交报价</el-button>
        </div>
    </form>
</template>
<style scoped>
.quote-total {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    flex-wrap: wrap;
    margin: 24px 0 0;
    padding: 14px 18px;
    background: #edf3fc;
    border-radius: 6px;
    color: #36567c;
}
.quote-total strong {
    font-size: 21px;
    color: #184f9b;
    font-variant-numeric: tabular-nums;
}
.offer-notes {
    grid-column: 1 / -1;
}
.offer-attachments {
    margin-top: 24px;
    border: 1px solid var(--app-border);
    border-radius: 7px;
    overflow: hidden;
}
.offer-attachments .file-picker h3 {
    margin: 0;
    font-size: 15px;
}
.file-picker,
.offer-files li {
    display: flex;
    align-items: center;
    gap: 8px;
}
.file-picker {
    flex-wrap: wrap;
    padding: 10px 14px;
    background: var(--app-canvas);
}
.file-picker span {
    color: var(--app-muted);
    font-size: 12px;
}
.file-picker button,
.offer-files button {
    font: inherit;
    cursor: pointer;
}
.file-picker button {
    margin-inline-start: auto;
    padding: 6px 10px;
    border: 1px solid var(--app-border);
    border-radius: 6px;
    background: var(--app-surface);
    color: var(--app-accent);
}
.file-picker button:disabled {
    color: var(--app-muted);
    cursor: default;
    opacity: 0.6;
}
.offer-files {
    display: grid;
    margin: 0;
    padding: 0;
    list-style: none;
}
.offer-files li {
    padding: 3px 14px;
    border-top: 1px solid var(--app-border);
}
.offer-files :deep(.attachment-file) {
    flex: 1;
    min-width: 0;
    padding-inline: 0;
    border: 0;
}
.offer-files :deep(.attachment-file span) {
    flex: 1;
}
.offer-files li > button {
    flex: none;
    padding: 5px;
    border: 0;
    background: transparent;
    color: var(--app-muted);
}
.offer-files li > button:hover {
    color: var(--el-color-danger);
}
</style>
