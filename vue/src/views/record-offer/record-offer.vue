<script setup lang="ts">
import { computed, ref } from 'vue';
import { ElMessage } from 'element-plus';
import dayjs from 'dayjs';
import { units, scopes, money, type Unit } from '../../api/procurement';
import { supplierQuotes, type InquiryLine } from '../../api/procurement-workflow';
import { selectProcurementFiles, encodeProcurementFiles } from '../../composables/procurement-files';

const props = defineProps<{ line: InquiryLine }>();
const emit = defineEmits<{ submitted: [] }>();
const prior = props.line.invitations[0]?.quote;
const previous = prior?.isWithdrawn ? null : prior;
const form = ref({
    unit: previous?.unit ?? props.line.unit,
    scope: previous?.scope ?? '包工包料',
    netPrice: previous?.netPrice ?? 0,
    tax: previous?.taxRate ?? 13,
    freight: previous?.freight ?? 0,
    delivery: previous?.deliveryDate?.slice(0, 10) ?? '',
    validUntil: previous?.validUntil ? dayjs(previous.validUntil).format('YYYY-MM-DD') : '',
    notes: previous?.notes ?? '',
});
const files = ref<File[]>([]);
const saving = ref(false);
const total = computed(() => {
    const { unit, quantity, kgPerPiece } = props.line;
    const mass = (value: Unit) => (value === '吨' ? 1000 : value === 'kg' ? 1 : kgPerPiece);
    const source = mass(unit),
        target = mass(form.value.unit);
    const count = unit === form.value.unit ? quantity : source && target ? (quantity * source) / target : null;
    return count === null ? null : count * form.value.netPrice * (1 + form.value.tax / 100) + form.value.freight;
});
async function submit() {
    if (saving.value) return;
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
        ElMessage.warning('请核对报价、单位换算、交期和报价有效期。');
        return;
    }
    saving.value = true;
    try {
        await supplierQuotes.submit({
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
            attachments: await encodeProcurementFiles(files.value).catch((error) => {
                ElMessage.error(error.message);
                throw error;
            }),
        });
        ElMessage.success('报价已提交至采购方');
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
        <h3>{{ line.productName }} · 报价条件</h3>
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
            <label class="field">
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
        <h3>交付与附件</h3>
        <div class="fields">
            <label class="field">
                <span class="field-caption">交货日期</span>
                <el-date-picker v-model="form.delivery" type="date" value-format="YYYY-MM-DD" />
            </label>
            <label class="field">
                <span class="field-caption">报价有效至</span>
                <el-date-picker v-model="form.validUntil" type="date" value-format="YYYY-MM-DD" />
            </label>
            <label class="field">
                报价附件（最多 3 个，每个 1 MB）
                <input class="offer-file" type="file" multiple @change="files = selectProcurementFiles($event)" />
            </label>
            <label class="field">
                <span class="field-caption">报价备注</span>
                <el-input v-model="form.notes" type="textarea" maxlength="1000" />
            </label>
        </div>
        <p class="quote-total">
            需求 {{ line.quantity }} {{ line.unit }} · 含税到厂金额
            <strong>{{ money(total) }}</strong>
        </p>
        <div class="form-actions">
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
.offer-file {
    min-width: 0;
    width: 100%;
    padding: 4px;
    border: 1px dashed #afc1d9;
    border-radius: 5px;
    font: inherit;
    color: var(--app-muted);
}
.offer-file::file-selector-button {
    height: 28px;
    background: #edf3fc;
    border: 0;
    border-radius: 3px;
    margin-inline-end: 8px;
    color: #245795;
    cursor: pointer;
}
</style>
