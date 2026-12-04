<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import dayjs from 'dayjs';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { t } from '../../api';
import { purchaseInquiries, type Inquiry, type Quote } from '../../api/procurement-workflow';
import { money } from '../../api/procurement';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
import ProcurementPanel from '../../components/procurement-panel/procurement-panel.vue';

const route = useRoute(),
    router = useRouter();
const inquiryId = ref<number>();
const lineId = ref<number>();
const candidates = ref<Inquiry[]>([]);
const detail = ref<Inquiry>();
const offers = ref<Quote[]>([]);
const winner = ref<number>();
const reason = ref('');
const loading = ref(false);
const saving = ref(false);
const failed = ref(false);
const line = computed(() => detail.value?.lines.find((item) => item.id === lineId.value));
const sealed = computed(
    () => detail.value?.sealedBids && !detail.value.closedAt && dayjs(detail.value.closesAt).isAfter(dayjs())
);
let detailRequest = 0;
let offerRequest = 0;
let searchRequest = 0;
const listFailed = ref(false);
const listing = ref(false);
async function searchInquiries(keyword = '', openFirst = false) {
    const id = ++searchRequest;
    listFailed.value = false;
    listing.value = true;
    try {
        const result = await purchaseInquiries.list({ SkipCount: 0, MaxResultCount: 20, Keyword: keyword });
        if (id !== searchRequest) return;
        candidates.value = result.items;
        if (openFirst && !inquiryId.value && result.items.length && route.name === 'compare-offers') {
            void loadInquiry(result.items[0].id);
        }
    } catch {
        if (id === searchRequest) listFailed.value = true;
    } finally {
        if (id === searchRequest) listing.value = false;
    }
}
async function loadInquiry(id?: number, preferredLine?: number) {
    const ticket = ++detailRequest;
    ++offerRequest;
    inquiryId.value = id;
    detail.value = undefined;
    lineId.value = undefined;
    offers.value = [];
    failed.value = false;
    loading.value = !!id;
    if (!id) return;
    try {
        const result = await purchaseInquiries.get(id);
        if (ticket !== detailRequest) return;
        detail.value = result;
        lineId.value = (result.lines.find((item) => item.id === preferredLine)
            ?? result.lines.find((item) => !item.awarded && item.invitations?.some((v) => v.quote && !v.quote.isWithdrawn))
            ?? result.lines.find((item) => !item.awarded)
            ?? result.lines[0])?.id;
        loading.value = false;
        void loadComparison();
    } catch {
        if (ticket === detailRequest) failed.value = true;
        if (ticket === detailRequest) loading.value = false;
    }
}
async function loadComparison() {
    const ticket = ++offerRequest;
    offers.value = [];
    winner.value = undefined;
    reason.value = '';
    failed.value = false;
    if (!lineId.value || sealed.value) return;
    loading.value = true;
    try {
        const result = await purchaseInquiries.compare(lineId.value);
        if (ticket === offerRequest) offers.value = result;
    } catch {
        if (ticket === offerRequest) failed.value = true;
    } finally {
        if (ticket === offerRequest) loading.value = false;
    }
}
watch(
    () => [route.name, route.query.inquiry, route.query.line],
    ([name, id, line]) => {
        if (name !== 'compare-offers') return;
        void loadInquiry(Number(id) || undefined, Number(line) || undefined);
        void searchInquiries('', !Number(id));
    },
    { immediate: true }
);
function selectLine(id: number) {
    if (id === lineId.value) return;
    lineId.value = id;
    void loadComparison();
}
type ComparisonRow = { label: string; values?: string[]; total?: boolean; difference?: boolean; files?: boolean };
const activeOffers = computed(() =>
    offers.value.filter((offer) => !offer.isWithdrawn).sort((a, b) => {
        const aTotal = a.deliveredTotal != null && Number.isFinite(a.deliveredTotal) ? a.deliveredTotal : Infinity;
        const bTotal = b.deliveredTotal != null && Number.isFinite(b.deliveredTotal) ? b.deliveredTotal : Infinity;
        return aTotal - bTotal;
    })
);
const withdrawnCount = computed(() => offers.value.filter((offer) => offer.isWithdrawn).length);
const canAward = computed(() => line.value && !line.value.awarded && !detail.value?.voidedAt && !sealed.value);
const chosen = computed(() => activeOffers.value.find((offer) => offer.id === winner.value));
const comparison = computed<ComparisonRow[]>(() =>
    activeOffers.value.length
        ? [
              { label: 'ProcessingScope', values: activeOffers.value.map((o) => o.scope || '—') },
              { label: 'NetUnitPrice', values: activeOffers.value.map((o) => t('NetPricePerUnit', undefined, o.netPrice, o.unit || '—')) },
              { label: 'TaxRate', values: activeOffers.value.map((o) => o.taxRate + '%') },
              { label: 'FreightIncludingTax', values: activeOffers.value.map((o) => money(o.freight)) },
              { label: 'DeliveredTotalIncludingTax', total: true, values: activeOffers.value.map((o) => money(o.deliveredTotal)) },
              { label: 'DifferenceFromLowest', difference: true, values: priceGapValues.value },
              { label: 'DeliveryDate', values: activeOffers.value.map((o) => o.deliveryDate?.slice(0, 10) || t('NotProvided', 'Not provided')) },
              { label: 'DeliveryAssessment', values: activeOffers.value.map((o) => deliveryAssessment(o).text) },
              { label: 'QuoteValidityStatus', values: activeOffers.value.map((o) => validityAssessment(o).text) },
              { label: 'QuoteSubmittedAt', values: activeOffers.value.map((o) => dayjs(o.submittedAt).format('YYYY-MM-DD HH:mm')) },
              { label: 'Notes', values: activeOffers.value.map((o) => o.notes || '—') },
              { label: 'ValidUntil', values: activeOffers.value.map((o) => (o.validUntil ? dayjs(o.validUntil).format('YYYY-MM-DD HH:mm') : t('NotProvided', 'Not provided'))) },
              { label: 'QuoteNumberAndVersion', values: activeOffers.value.map((o) => o.quoteNumber + ' · V' + o.version) },
              { label: 'Attachments', files: true },
          ]
        : []
);
const scopeNeedsReview = computed(() => {
    const scopes = activeOffers.value.map((offer) => offer.scope?.trim() || '');
    return scopes.some((scope) => !scope) || new Set(scopes).size > 1;
});
const pricedOffers = computed(() =>
    activeOffers.value.filter((offer) => offer.deliveredTotal !== null && Number.isFinite(offer.deliveredTotal))
);
const priceSummary = computed(() => {
    const priced = pricedOffers.value;
    if (!priced.length) return undefined;
    const sorted = [...priced].sort((a, b) => (a.deliveredTotal ?? Infinity) - (b.deliveredTotal ?? Infinity));
    const lowest = sorted[0];
    const highest = sorted[sorted.length - 1];
    const low = lowest.deliveredTotal!;
    const high = highest.deliveredTotal!;
    const spread = high - low;
    return {
        lowest,
        highest,
        average: priced.reduce((sum, offer) => sum + offer.deliveredTotal!, 0) / priced.length,
        spread,
        spreadPercent: high > 0 ? (spread / high) * 100 : 0,
        count: priced.length,
    };
});
const priceGapValues = computed(() => {
    const lowest = priceSummary.value?.lowest.deliveredTotal;
    return activeOffers.value.map((offer) => {
        if (offer.deliveredTotal === null || !Number.isFinite(offer.deliveredTotal) || lowest === undefined) return '—';
        const gap = Math.max(0, offer.deliveredTotal - lowest);
        if (gap === 0) return `${money(0)} (${t('Lowest', 'Lowest')})`; 
        const percent = lowest > 0 ? `（+${((gap / lowest) * 100).toFixed(1)}%）` : '';
        return `${money(gap)}${percent}`;
    });
});
type Assessment = { text: string; type: 'success' | 'danger' | 'warning' | 'info' };
function deliveryAssessment(offer: Quote): Assessment {
    if (!offer.deliveryDate) return { text: t('DeliveryDateNotProvided', 'Delivery date not provided'), type: 'warning' };
    const offeredDate = dayjs(offer.deliveryDate);
    if (!offeredDate.isValid()) return { text: t('InvalidDeliveryDate', 'Invalid delivery date'), type: 'danger' };
    if (!line.value?.requiredDeliveryDate) return { text: offeredDate.format('YYYY-MM-DD'), type: 'info' };
    const requiredDate = dayjs(line.value.requiredDeliveryDate);
    if (!requiredDate.isValid()) return { text: offeredDate.format('YYYY-MM-DD'), type: 'info' };
    const days = offeredDate.startOf('day').diff(requiredDate.startOf('day'), 'day');
    if (days > 0) return { text: t('DeliveryLateDays', '{0} days late', days), type: 'danger' };
    if (days < 0) return { text: t('DeliveryEarlyDays', '{0} days early', Math.abs(days)), type: 'success' };
    return { text: t('DeliveryOnTime', 'On time'), type: 'success' };
}
function validityAssessment(offer: Quote): Assessment {
    if (!offer.validUntil) return { text: t('ValidityNotProvided', 'Validity not provided'), type: 'warning' };
    const validUntil = dayjs(offer.validUntil);
    if (!validUntil.isValid()) return { text: t('InvalidValidityDate', 'Invalid validity date'), type: 'warning' };
    const expiry = offer.validUntil.length === 10 ? validUntil.endOf('day') : validUntil;
    return expiry.isBefore(dayjs()) ? { text: t('QuoteExpired', 'Quote expired'), type: 'danger' } : { text: t('QuoteValid', 'Quote valid'), type: 'success' };
}
async function confirm() {
    if (saving.value || !canAward.value) return;
    if (!chosen.value || !reason.value.trim()) {
        ElMessage.warning(t('AwardValidationFailed', 'Select a valid supplier quote and enter an award reason.'));
        return;
    }
    saving.value = true;
    try {
        const decision = await purchaseInquiries.award(chosen.value.id, reason.value.trim());
        ElMessage.success(t('AwardArchived', 'Award archived'));
        await router.push({ name: 'award-archive', query: { line: decision.lineId } });
    } catch {
        // The API client reports stale quote versions and other errors.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <ProcurementPanel class="compare-page">
        <template #heading><h2>{{ t('CompareByItem') }}</h2></template>
        <template #actions>
            <el-select v-model="inquiryId" filterable remote :remote-method="searchInquiries" :loading="listing"
                :aria-label="t('SelectInquiry', 'Select inquiry')" :placeholder="t('SearchInquiryNumberOrSubject')" class="inquiry-picker"
                :disabled="saving" @change="(id) => loadInquiry(id)">
                <el-option v-for="item in candidates" :key="item.id" :value="item.id" :label="item.title + ' · ' + item.number" />
                <el-option v-if="detail && !candidates.some((item) => item.id === detail?.id)"
                    :value="detail.id" :label="detail.title + ' · ' + detail.number" />
            </el-select>
            <el-button :disabled="loading || saving" @click="inquiryId ? loadInquiry(inquiryId, lineId) : searchInquiries('', true)">{{ t('Refresh') }}</el-button>
        </template>
        <el-alert v-if="listFailed" :title="t('InquiryListLoadFailed', 'Failed to load inquiries')" type="error" :closable="false">
            <el-button link @click="searchInquiries('', !inquiryId)">{{ t('Retry') }}</el-button>
        </el-alert>
        <section v-if="detail" class="workspace">
            <aside class="products">
                <h3>{{ t('InquiryProducts', 'Inquiry products') }} <small>{{ t('ProductCount', undefined, detail.lines.length) }}</small></h3>
                <nav :aria-label="t('SelectProductDetails')">
                    <button v-for="item in detail.lines" :key="item.id" type="button" :aria-pressed="item.id === lineId"
                        :disabled="saving" @click="selectLine(item.id)">
                        <strong>{{ item.productName }}</strong>
                        <span>{{ [item.specification, item.quantity + ' ' + item.unit].filter(Boolean).join(' · ') }}</span>
                        <small>{{ t('SupplierQuoteProgress', '{0} quoted / {1} invited', item.invitations?.filter((invitation) => invitation.quote && !invitation.quote.isWithdrawn).length ?? 0, item.invitations?.length ?? 0) }}</small>
                        <small v-if="item.awarded">{{ t('Awarded') }}</small>
                    </button>
                </nav>
            </aside>
            <article v-loading="loading" class="comparison">
                <template v-if="line">
                    <div class="product-heading">
                        <h3>{{ line.productName }}</h3>
                        <el-tag v-if="detail.voidedAt" type="danger">{{ t('Voided') }}</el-tag>
                        <el-tag v-else-if="line.awarded" type="success">{{ t('Awarded') }}</el-tag>
                    </div>
                    <p class="facts">{{ [line.specification, line.material, t('RequiredQuantity') + ' ' + line.quantity + ' ' + line.unit,
                        line.requiredDeliveryDate && t('RequiredDeliveryDate') + ' ' + line.requiredDeliveryDate.slice(0, 10)].filter(Boolean).join(' · ') }}</p>
                    <el-alert v-if="sealed" :title="t('SealedInquiryInProgress')" type="info" :closable="false" />
                    <el-alert v-else-if="failed" :title="t('QuoteLoadFailed', 'Failed to load quotes. Refresh to retry.')" type="error" :closable="false" />
                    <template v-else-if="offers.length">
                        <el-alert v-if="withdrawnCount && !activeOffers.length" :title="t('AllQuotesWithdrawn', 'All {0} quotes have been withdrawn; no valid quotes are available.', withdrawnCount)" type="warning" :closable="false" />
                        <template v-if="activeOffers.length">
                            <el-alert v-if="withdrawnCount" :title="t('WithdrawnQuotesExcluded', '{0} withdrawn quotes are excluded from comparison.', withdrawnCount)" type="info" :closable="false" />
                        <el-alert v-if="scopeNeedsReview" :title="t('ScopeReviewRequired', 'Processing scopes differ or are missing. Review before awarding.')" type="warning" :closable="false" />
                        <section v-if="priceSummary" class="price-summary" :aria-label="t('PriceAnalysis', 'Price analysis')">
                            <div class="summary-heading"><strong>{{ t('DeliveredPriceAnalysis', 'Delivered price analysis (including tax)') }}</strong><small>{{ t('ComparableQuoteCount', '{0} quotes with calculable totals', priceSummary.count) }}</small></div>
                            <div class="summary-grid">
                                <div class="summary-card"><span>{{ t('LowestQuote', 'Lowest quote') }}</span><strong>{{ money(priceSummary.lowest.deliveredTotal) }}</strong><small>{{ priceSummary.lowest.supplierName }}</small></div>
                                <div class="summary-card"><span>{{ t('HighestQuote', 'Highest quote') }}</span><strong>{{ money(priceSummary.highest.deliveredTotal) }}</strong><small>{{ priceSummary.highest.supplierName }}</small></div>
                                <div class="summary-card"><span>{{ t('AverageQuote', 'Average quote') }}</span><strong>{{ money(priceSummary.average) }}</strong><small>{{ t('ComparableQuotesOnly', 'Based on quotes with calculable totals') }}</small></div>
                                <div class="summary-card"><span>{{ t('PriceSpread', 'Highest-to-lowest price difference') }}</span><strong>{{ money(priceSummary.spread) }}</strong><small>{{ t('ShareOfHighestQuote', '{0}% of the highest quote', priceSummary.spreadPercent.toFixed(1)) }}</small></div>
                            </div>
                            <p v-if="scopeNeedsReview" class="summary-note">{{ t('ScopePriceAnalysisDisclaimer', 'Processing scopes differ or are missing. These figures summarize quotes, not actual procurement cost rankings.') }}</p>
                        </section>
                        <div class="matrix" tabindex="0" :aria-label="t('SupplierQuoteComparison', 'Supplier quote comparison')">
                            <table>
                                <thead><tr><th scope="col">{{ t('ComparisonItem', 'Comparison item') }}</th>
                                    <th v-for="offer in activeOffers" :key="offer.id" scope="col" :class="{ picked: winner === offer.id }">
                                        <label v-if="canAward"><input v-model="winner" type="radio" name="winning-offer"
                                            :value="offer.id" :disabled="saving" /><span class="supplier-heading"><strong>{{ offer.supplierName }}</strong><small>{{ offer.quoteNumber }} · V{{ offer.version }}</small></span></label>
                                        <span v-else class="supplier-heading"><strong>{{ offer.supplierName }}</strong><small>{{ offer.quoteNumber }} · V{{ offer.version }}</small></span>
                                    </th>
                                </tr></thead>
                                <tbody><tr v-for="row in comparison" :key="row.label">
                                    <th scope="row">{{ t(row.label) }}</th>
                                    <td v-for="(offer, index) in activeOffers" :key="offer.id" :class="{ picked: winner === offer.id }">
                                        <template v-if="row.files">
                                            <ProcurementAttachment v-for="file in offer.attachments" :key="file.id" :file="file" />
                                            <span v-if="!offer.attachments.length">—</span>
                                        </template>
                                        <strong v-else-if="row.total">{{ row.values?.[index] }}
                                            <small v-if="priceSummary?.lowest.id === offer.id" class="lowest">{{ t('Lowest', 'Lowest') }}</small>
                                        </strong>
                                        <strong v-else-if="row.difference" class="price-difference">{{ row.values?.[index] }}</strong>
                                        <el-tag v-else-if="row.label === 'QuoteValidityStatus' || row.label === 'DeliveryAssessment'"
                                            size="small"
                                            :type="row.label === 'QuoteValidityStatus' ? validityAssessment(offer).type : deliveryAssessment(offer).type">
                                            {{ row.values?.[index] || '—' }}
                                        </el-tag>
                                        <template v-else>{{ row.values?.[index] || '—' }}</template>
                                    </td>
                                </tr></tbody>
                            </table>
                        </div>
                        <form v-if="canAward" class="decision" @submit.prevent="confirm">
                            <h3>{{ t('AwardDecision', 'Award decision') }} <small>{{ chosen?.supplierName || t('SelectSupplierInHeader', 'Select a supplier in the table header') }}</small></h3>
                            <p v-if="chosen" class="decision-hint">{{ t('DeliveredTotalIncludingTax') }}: {{ money(chosen.deliveredTotal) }} · {{ deliveryAssessment(chosen).text }} · {{ validityAssessment(chosen).text }}</p>
                            <p v-else class="decision-hint">{{ t('AwardDecisionHint', 'After selecting a supplier, consider price, delivery and scope when entering the award reason.') }}</p>
                            <div><el-input v-model="reason" :aria-label="t('AwardReason')" :placeholder="t('AwardReasonPlaceholder', 'Enter the award reason, such as price, delivery or processing capabilities')" maxlength="1000" />
                                <el-button type="primary" native-type="submit" :disabled="!chosen || !reason.trim()" :loading="saving">{{ t('ConfirmAward', 'Confirm award') }}</el-button></div>
                        </form>
                        </template>
                        <el-empty v-else :image-size="60" :description="t('NoValidQuotes', 'No valid quotes')" />
                    </template>
                    <el-empty v-else-if="!loading" :image-size="60" :description="t('NoValidQuotes', 'No valid quotes')" />
                </template>
                <el-empty v-else :description="t('NoInquiryProducts', 'No products in this inquiry')" />
            </article>
        </section>
        <el-empty v-else :image-size="64" :description="loading || listing ? t('Loading') : failed ? t('InquiryLoadFailed') : listFailed ? t('InquiryUnavailable', 'Inquiries unavailable') : t('NoInquiries', 'No inquiries')" />
    </ProcurementPanel>
</template>
<style scoped>
.compare-page { container-type: inline-size; }
h2, h3, p { margin: 0; }
h2 { font-size: 18px; }
h3 { font-size: 16px; }
small, .facts, .products button span { font-size: 13px; font-weight: 400; color: var(--el-text-color-secondary); }
.inquiry-picker { width: min(370px, 63vw); }
.workspace { display: grid; grid-template-columns: clamp(190px, 20%, 280px) minmax(0, 1fr); gap: 24px; }
.products { padding-right: 16px; border-right: 1px solid var(--app-border); }
.products h3, .decision h3 { margin-bottom: 12px; }
.products small, .decision small { margin-left: 6px; }
.products nav { display: grid; gap: 5px; max-height: 68vh; overflow: auto; }
.products button { display: grid; gap: 4px; padding: 12px; text-align: left; font: inherit; color: inherit; background: white; border: 1px solid var(--app-border); border-radius: 7px; cursor: pointer; overflow-wrap: anywhere; }
.products button[aria-pressed=true] { background: var(--el-color-primary-light-9); border-color: var(--el-color-primary-light-5); color: var(--el-color-primary); }
.products button small { margin-left: 0; }
.supplier-heading { display: grid; gap: 4px; min-width: 0; }
.supplier-heading small { display: block; margin-left: 0; font-weight: 400; }
.price-difference { font-variant-numeric: tabular-nums; }
.matrix .el-tag { max-width: 100%; white-space: normal; height: auto; min-height: 22px; }
.comparison { min-width: 0; }
.product-heading, .decision div { display: flex; align-items: center; gap: 10px; }
.facts { margin: 6px 0 14px; }
.matrix { overflow: auto; max-height: 58vh; margin: 12px 0; border: 1px solid var(--app-border); border-radius: 8px; }
.matrix thead th { position: sticky; top: 0; z-index: 2; }
.matrix thead th:first-child { z-index: 3; }
.matrix th, .matrix td { font-variant-numeric: tabular-nums; }
.matrix td { vertical-align: top; }
.price-summary { margin: 14px 0; }
.summary-heading { display: flex; align-items: center; justify-content: space-between; gap: 8px; flex-wrap: wrap; margin-bottom: 10px; }
.summary-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(150px, 100%), 1fr)); gap: 10px; }
.summary-card { display: grid; gap: 6px; min-width: 0; padding: 12px; border: 1px solid var(--app-border); border-radius: 6px; background: var(--app-surface); }
.summary-card > span, .summary-card > small, .summary-note, .decision-hint { font-size: 12px; color: var(--app-muted); overflow-wrap: anywhere; }
.summary-card > strong { font-size: 19px; font-weight: 600; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
.summary-note, .decision-hint { margin: 8px 0 12px; }
table { width: 100%; border-collapse: separate; border-spacing: 0; font-size: 14px; }
th, td { min-width: 145px; max-width: 320px; padding: 9px 12px; text-align: left; border-bottom: 1px solid var(--app-border); overflow-wrap: anywhere; }
thead th, tbody th { background: var(--el-fill-color-light); }
tr > th:first-child { position: sticky; left: 0; z-index: 1; width: 125px; min-width: 102px; }
tbody th { font-weight: 500; }
tbody tr:last-child > * { border-bottom: 0; }
th label { display: flex; gap: 7px; align-items: center; cursor: pointer; }
input { accent-color: var(--el-color-primary); }
.picked { background: var(--el-color-primary-light-9); }
.lowest { color: var(--el-color-success-dark-2); }
.decision { padding: 14px; background: var(--el-fill-color-light); border-radius: 8px; }
@container (max-width: 750px) {
    .workspace { grid-template-columns: minmax(0, 1fr); gap: 16px; }
    .products { border: 0; padding: 0; }
    .products nav { grid-template-columns: repeat(auto-fit, minmax(min(140px, 100%), 1fr)); max-height: 190px; }
}
</style>
