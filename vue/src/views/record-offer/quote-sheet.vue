<script setup lang="ts">
import { computed, reactive, ref, watchEffect } from 'vue';
import { ElMessage } from 'element-plus';
import { money } from '../../api/procurement';
import { supplierQuotes, type Inquiry, type InquiryLine, type QuoteDraft } from '../../api/procurement-workflow';
import { createQuoteLineDraft, type QuoteLineDraft } from './quote-line-draft';
import InquiryRequirements from './inquiry-requirements.vue';
import RecordOffer from './record-offer.vue';

const props = defineProps<{ lines: InquiryLine[]; inquiry: Inquiry }>();
const emit = defineEmits<{ submitted: [] }>();
const selected = ref(props.lines.map((line) => line.id));
const expanded = ref<number>();
const draftsById = reactive(new Map<number, QuoteLineDraft>());
watchEffect(() => {
    for (const line of props.lines) {
        if (!draftsById.has(line.id)) draftsById.set(line.id, createQuoteLineDraft(line));
    }
});
const rows = computed(() => props.lines.map((line) => ({ line, draft: draftsById.get(line.id)! })));
const editors = ref<InstanceType<typeof RecordOffer>[]>([]);
const byId = computed(() => new Map(editors.value.map((editor) => [editor.lineId, editor])));
const saving = ref(false);
const bulkDatesOpen = ref(false);
const bulkDelivery = ref('');
const bulkValidity = ref('');
function fillDates() {
    for (const { line, draft } of rows.value) {
        if (!selected.value.includes(line.id)) continue;
        if (bulkDelivery.value && !draft.delivery) draft.delivery = bulkDelivery.value;
        if (bulkValidity.value && !draft.validUntil) draft.validUntil = bulkValidity.value;
    }
    bulkDatesOpen.value = false;
}
const amount = computed(() => {
    let cents = 0;
    for (const id of selected.value) {
        const total = byId.value.get(id)?.total;
        if (total == null) return null;
        cents += Math.round((total + Number.EPSILON) * 100);
    }
    return cents / 100;
});

async function submit() {
    if (saving.value || !selected.value.length) return;
    saving.value = true;
    try {
        const drafts: QuoteDraft[] = [];
        for (const line of props.lines.filter((line) => selected.value.includes(line.id))) {
            const draft = await byId.value.get(line.id)?.prepare();
            if (!draft) {
                expanded.value = line.id;
                document.getElementById(`quote-product-${line.id}`)?.scrollIntoView({ block: 'center' });
                return;
            }
            drafts.push(draft);
        }
        const [result] = await supplierQuotes.submitSheet(drafts);
        ElMessage.success(`已提交 ${drafts.length} 项产品：${result.quoteNumber} · V${result.version}`);
        emit('submitted');
    } catch {
        // Validation and request errors leave every product draft available for correction.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <section class="quote-sheet" :inert="saving" v-loading="saving">
        <InquiryRequirements :inquiry="inquiry" />
        <div class="sheet-toolbar">
            <h2>产品报价明细</h2>
            <el-button
                plain
                :disabled="!selected.length"
                :aria-expanded="bulkDatesOpen"
                @click="bulkDatesOpen = !bulkDatesOpen">
                批量填日期
            </el-button>
        </div>
        <div v-if="bulkDatesOpen" class="bulk-dates">
            <label>
                交货日期
                <el-date-picker v-model="bulkDelivery" type="date" value-format="YYYY-MM-DD" />
            </label>
            <label>
                报价有效至
                <el-date-picker v-model="bulkValidity" type="date" value-format="YYYY-MM-DD" />
            </label>
            <el-button :disabled="!selected.length || (!bulkDelivery && !bulkValidity)" @click="fillDates">
                填入已选产品的空白日期
            </el-button>
        </div>
        <div class="column-head" aria-hidden="true">
            <span>本次报价产品 / 需求</span>
            <span>未税单价</span>
            <span>交货日期</span>
            <span>报价有效至</span>
            <span>含税到厂金额</span>
        </div>
        <article
            v-for="{ line, draft } in rows"
            :key="line.id"
            class="product-row"
            :id="`quote-product-${line.id}`"
            :aria-label="line.productName">
            <header>
                <label class="product-title">
                    <input
                        type="checkbox"
                        v-model="selected"
                        :value="line.id"
                        :aria-label="'选择 ' + line.productName" />
                    <strong>{{ line.productName }}</strong>
                </label>
                <span>
                    {{
                        [line.material, line.specification, '需求 ' + line.quantity + ' ' + line.unit]
                            .filter(Boolean)
                            .join(' · ')
                    }}
                </span>
                <span v-if="line.drawing">图号 {{ line.drawing }}</span>
                <span v-if="line.requiredDeliveryDate">要求交货 {{ line.requiredDeliveryDate.slice(0, 10) }}</span>
            </header>
            <div class="product-fields">
                <label>
                    <span>未税单价</span>
                    <el-input-number
                        v-model="draft.netPrice"
                        :min="0"
                        :precision="4"
                        :controls="false"
                        :disabled="!selected.includes(line.id)"
                        :aria-label="line.productName + ' 未税单价'">
                        <template #suffix>元/{{ draft.unit }}</template>
                    </el-input-number>
                </label>
                <label>
                    <span>交货日期</span>
                    <el-date-picker
                        v-model="draft.delivery"
                        type="date"
                        value-format="YYYY-MM-DD"
                        placeholder="选择交货日期"
                        :disabled="!selected.includes(line.id)" />
                </label>
                <label>
                    <span>报价有效至</span>
                    <el-date-picker
                        v-model="draft.validUntil"
                        type="date"
                        value-format="YYYY-MM-DD"
                        placeholder="选择有效期"
                        :disabled="!selected.includes(line.id)" />
                </label>
            </div>
            <div class="row-actions">
                <button
                    type="button"
                    :aria-expanded="expanded === line.id"
                    @click="expanded = expanded === line.id ? undefined : line.id">
                    {{ expanded === line.id ? '收起条件' : '税费及其他条件' }}
                </button>
                <span>
                    <span class="amount-label">含税到厂金额</span>
                    <strong>{{ money(byId.get(line.id)?.total ?? null) }}</strong>
                </span>
            </div>
            <RecordOffer
                ref="editors"
                v-show="expanded === line.id"
                grouped
                :draft="draft"
                :inquiry="inquiry"
                :line="line" />
        </article>
        <footer>
            <strong>{{ selected.length }} 项产品 · 合计 {{ money(amount) }}</strong>
            <el-button type="primary" :disabled="!selected.length || saving" @click="submit">提交整份报价</el-button>
        </footer>
    </section>
</template>
<style scoped>
.quote-sheet {
    container-type: inline-size;
    max-width: 1600px;
    margin: auto;
}
h2 {
    font-size: 16px;
}
.product-row {
    min-width: 0;
    margin: 12px 0;
    padding: 12px 16px;
    border: 1px solid var(--app-border);
    border-radius: 7px;
}
.product-row header,
.product-title,
.row-actions {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 8px 14px;
}
.product-row header,
.row-actions {
    color: var(--app-muted);
    font-size: 13px;
}
.product-title {
    gap: 6px;
    color: var(--app-text);
}
.product-fields {
    margin: 12px 0;
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(180px, 100%), 1fr));
    gap: 10px 16px;
}
.product-fields label {
    display: grid;
    min-width: 0;
    gap: 5px;
    font-size: 13px;
}
.product-fields :deep(.el-input-number),
.product-fields :deep(.el-date-editor) {
    width: 100%;
    min-width: 0;
}
.row-actions {
    justify-content: space-between;
}
.row-actions button {
    border: 0;
    background: transparent;
    padding: 4px 0;
    color: var(--app-accent);
    font: inherit;
    cursor: pointer;
}
.sheet-toolbar,
.bulk-dates {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 12px;
    padding-block: 12px;
}
.sheet-toolbar {
    justify-content: space-between;
}
.bulk-dates label {
    display: grid;
    gap: 4px;
    font-size: 13px;
}
.column-head {
    display: none;
}
@container (min-width: 840px) {
    .column-head,
    .product-row {
        display: grid;
        grid-template-columns: minmax(180px, 1.55fr) repeat(3, minmax(130px, 1fr)) minmax(132px, 0.85fr);
        align-items: center;
        gap: 10px;
        padding: 10px 14px;
    }
    .column-head {
        background: var(--app-canvas);
        color: var(--app-muted);
        font-size: 13px;
        font-weight: 600;
    }
    .product-row {
        margin: 0;
        border: 0;
        border-bottom: 1px solid var(--app-border);
        border-radius: 0;
    }
    .product-row header {
        align-items: start;
        flex-direction: column;
        gap: 3px;
        overflow-wrap: anywhere;
    }
    .product-fields {
        display: contents;
    }
    .product-fields label > span,
    .amount-label {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
    }
    .row-actions {
        align-items: start;
        flex-direction: column-reverse;
        gap: 2px;
    }
    .product-row :deep(.business-form) {
        grid-column: 1 / -1;
        margin: 0;
        width: 100%;
        max-width: none;
    }
}
footer {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 12px;
    padding: 14px;
    border-top: 1px solid var(--app-border);
}
</style>
