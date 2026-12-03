<script setup lang="ts">
import { computed } from 'vue';
import dayjs from 'dayjs';
import type { Inquiry, InquiryLine } from '../../api/procurement-workflow';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
const props = defineProps<{ inquiry: Inquiry; line?: InquiryLine }>();
const inquiryFacts = computed(() => {
    const { inquiry, line } = props;
    return [
        ...(line
            ? [
                  ['产品', line.productName],
                  ['需求数量', `${line.quantity} ${line.unit}`],
                  ['材质', line.material],
                  ['规格', line.specification],
                  ['图号', line.drawing],
                  ['要求交货日期', line.requiredDeliveryDate?.slice(0, 10)],
              ]
            : []),
        ['报价截止', dayjs(inquiry.closesAt).format('YYYY-MM-DD HH:mm')],
        ['发票要求', inquiry.requiresInvoice ? '需要发票' : '无发票要求'],
        ['报价方式', inquiry.sealedBids ? '暗标' : '明标'],
    ].filter(([, value]) => value);
});
</script>
<template>
    <section class="inquiry-summary" aria-label="询价要求">
        <h2>询价要求</h2>
        <dl>
            <div v-for="[label, value] in inquiryFacts" :key="label">
                <dt>{{ label }}</dt>
                <dd>{{ value }}</dd>
            </div>
            <div v-if="inquiry.deliveryAddress" class="wide">
                <dt>送货地址</dt>
                <dd>{{ inquiry.deliveryAddress }}</dd>
            </div>
            <div v-if="inquiry.notes" class="wide">
                <dt>询价说明</dt>
                <dd>{{ inquiry.notes }}</dd>
            </div>
        </dl>
        <div v-if="inquiry.attachments.length" class="reference-files">
            <strong>采购方询价附件</strong>
            <ul>
                <li v-for="file in inquiry.attachments" :key="file.id">
                    <ProcurementAttachment :file="file" supplier show-action />
                </li>
            </ul>
        </div>
    </section>
</template>
<style scoped>
.inquiry-summary {
    padding: 14px 16px;
    border: 1px solid var(--app-border);
    border-radius: 7px;
    background: var(--app-canvas);
}
.inquiry-summary h2 {
    margin: 0 0 12px;
    font-size: 16px;
}
.inquiry-summary dl {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 220px), 1fr));
    gap: 8px 20px;
    margin: 0;
    font-size: 13px;
}
.inquiry-summary dl div {
    display: flex;
    align-items: baseline;
    gap: 8px;
}
.inquiry-summary dt {
    flex: none;
    color: var(--app-muted);
}
.inquiry-summary dd {
    margin: 0;
    overflow-wrap: anywhere;
    white-space: pre-line;
}
.inquiry-summary .wide {
    grid-column: 1 / -1;
}
.reference-files {
    margin-top: 12px;
    border-top: 1px solid var(--app-border);
    padding-top: 10px;
}
.reference-files strong {
    display: block;
    margin-bottom: 6px;
    font-size: 13px;
}
.reference-files ul {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    margin: 0;
    padding: 0;
    list-style: none;
}
.reference-files li {
    max-width: 100%;
}
</style>
