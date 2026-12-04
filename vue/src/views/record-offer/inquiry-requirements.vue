<script setup lang="ts">
import { computed } from 'vue';
import { t } from '../../api';
import dayjs from 'dayjs';
import type { Inquiry, InquiryLine } from '../../api/procurement-workflow';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
const props = defineProps<{ inquiry: Inquiry; line?: InquiryLine }>();
const inquiryFacts = computed(() => {
    const { inquiry, line } = props;
    return [
        ...(line
            ? [
                  ['Product', line.productName],
                  ['RequiredQuantity', `${line.quantity} ${line.unit}`],
                  ['Material', line.material],
                  ['Specification', line.specification],
                  ['DrawingNumber', line.drawing],
                  ['RequiredDeliveryDate', line.requiredDeliveryDate?.slice(0, 10)],
              ]
            : []),
        ['QuoteDeadline', dayjs(inquiry.closesAt).format('YYYY-MM-DD HH:mm')],
        ['InvoiceRequirement', t(inquiry.requiresInvoice ? 'InvoiceRequired' : 'NoInvoiceRequired')],
        ['BiddingMethod', t(inquiry.sealedBids ? 'SealedBid' : 'OpenBid')],
    ].filter(([, value]) => value);
});
</script>
<template>
    <section class="inquiry-summary" :aria-label="t('InquiryRequirements', 'Inquiry requirements')">
        <h2>{{ t('InquiryRequirements', 'Inquiry requirements') }}</h2>
        <dl>
            <div v-for="[label, value] in inquiryFacts" :key="label">
                <dt>{{ t(label) }}</dt>
                <dd>{{ value }}</dd>
            </div>
            <div v-if="inquiry.deliveryAddress" class="wide">
                <dt>{{ t('DeliveryAddress') }}</dt>
                <dd>{{ inquiry.deliveryAddress }}</dd>
            </div>
            <div v-if="inquiry.notes" class="wide">
                <dt>{{ t('InquiryNotes') }}</dt>
                <dd>{{ inquiry.notes }}</dd>
            </div>
        </dl>
        <div v-if="inquiry.attachments.length" class="reference-files">
            <strong>{{ t('BuyerInquiryAttachments', 'Buyer inquiry attachments') }}</strong>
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
