<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import dayjs from 'dayjs';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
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
              { label: '加工范围', values: activeOffers.value.map((o) => o.scope || '—') },
              { label: '原始未税单价', values: activeOffers.value.map((o) => o.netPrice + ' 元/' + (o.unit || '—')) },
              { label: '税率', values: activeOffers.value.map((o) => o.taxRate + '%') },
              { label: '含税运费', values: activeOffers.value.map((o) => money(o.freight)) },
              { label: '含税到厂金额', total: true, values: activeOffers.value.map((o) => money(o.deliveredTotal)) },
              { label: '较最低价差额', difference: true, values: priceGapValues.value },
              { label: '交货日期', values: activeOffers.value.map((o) => o.deliveryDate?.slice(0, 10) || '未提供') },
              { label: '交期评估', values: activeOffers.value.map(deliveryAssessment) },
              { label: '报价有效状态', values: activeOffers.value.map(validityAssessment) },
              { label: '报价提交时间', values: activeOffers.value.map((o) => dayjs(o.submittedAt).format('YYYY-MM-DD HH:mm')) },
              { label: '报价备注', values: activeOffers.value.map((o) => o.notes || '—') },
              { label: '有效至', values: activeOffers.value.map((o) => (o.validUntil ? dayjs(o.validUntil).format('YYYY-MM-DD HH:mm') : '未提供')) },
              { label: '报价单号 / 版本', values: activeOffers.value.map((o) => o.quoteNumber + ' · V' + o.version) },
              { label: '附件', files: true },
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
        if (gap === 0) return `${money(0)}（最低）`;
        const percent = lowest > 0 ? `（+${((gap / lowest) * 100).toFixed(1)}%）` : '';
        return `${money(gap)}${percent}`;
    });
});
function deliveryAssessment(offer: Quote) {
    if (!offer.deliveryDate) return '未提供交期';
    const offeredDate = dayjs(offer.deliveryDate);
    if (!offeredDate.isValid()) return '交期格式异常';
    if (!line.value?.requiredDeliveryDate) return offeredDate.format('YYYY-MM-DD');
    const requiredDate = dayjs(line.value.requiredDeliveryDate);
    if (!requiredDate.isValid()) return offeredDate.format('YYYY-MM-DD');
    const days = offeredDate.startOf('day').diff(requiredDate.startOf('day'), 'day');
    if (days > 0) return `延期 ${days} 天`;
    if (days < 0) return `提前 ${Math.abs(days)} 天`;
    return '按期交付';
}
function validityAssessment(offer: Quote) {
    if (!offer.validUntil) return '未提供有效期';
    const validUntil = dayjs(offer.validUntil);
    if (!validUntil.isValid()) return '有效期格式异常';
    const expiry = offer.validUntil.length === 10 ? validUntil.endOf('day') : validUntil;
    return expiry.isBefore(dayjs()) ? '报价已过期' : '报价有效';
}
async function confirm() {
    if (saving.value || !canAward.value) return;
    if (!chosen.value || !reason.value.trim()) {
        ElMessage.warning('请选择有效的厂商报价并填写定标理由');
        return;
    }
    saving.value = true;
    try {
        const decision = await purchaseInquiries.award(chosen.value.id, reason.value.trim());
        ElMessage.success('定标已归档');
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
        <template #heading><h2>逐项比价</h2></template>
        <template #actions>
            <el-select v-model="inquiryId" filterable remote :remote-method="searchInquiries" :loading="listing"
                aria-label="切换询价单" placeholder="按询价单号或主题搜索" class="inquiry-picker"
                :disabled="saving" @change="(id) => loadInquiry(id)">
                <el-option v-for="item in candidates" :key="item.id" :value="item.id" :label="item.title + ' · ' + item.number" />
                <el-option v-if="detail && !candidates.some((item) => item.id === detail?.id)"
                    :value="detail.id" :label="detail.title + ' · ' + detail.number" />
            </el-select>
            <el-button :disabled="loading || saving" @click="inquiryId ? loadInquiry(inquiryId, lineId) : searchInquiries('', true)">刷新</el-button>
        </template>
        <el-alert v-if="listFailed" title="询价单列表加载失败" type="error" :closable="false">
            <el-button link @click="searchInquiries('', !inquiryId)">重试</el-button>
        </el-alert>
        <section v-if="detail" class="workspace">
            <aside class="products">
                <h3>询价产品 <small>{{ detail.lines.length }} 项</small></h3>
                <nav aria-label="选择比价产品">
                    <button v-for="item in detail.lines" :key="item.id" type="button" :aria-pressed="item.id === lineId"
                        :disabled="saving" @click="selectLine(item.id)">
                        <strong>{{ item.productName }}</strong>
                        <span>{{ [item.specification, item.quantity + ' ' + item.unit].filter(Boolean).join(' · ') }}</span>
                        <small>{{ item.invitations?.filter((invitation) => invitation.quote && !invitation.quote.isWithdrawn).length ?? 0 }} 家已报价 / {{ item.invitations?.length ?? 0 }} 家受邀</small>
                        <small v-if="item.awarded">已定标</small>
                    </button>
                </nav>
            </aside>
            <article v-loading="loading" class="comparison">
                <template v-if="line">
                    <div class="product-heading">
                        <h3>{{ line.productName }}</h3>
                        <el-tag v-if="detail.voidedAt" type="danger">已作废</el-tag>
                        <el-tag v-else-if="line.awarded" type="success">已定标</el-tag>
                    </div>
                    <p class="facts">{{ [line.specification, line.material, '需求 ' + line.quantity + ' ' + line.unit,
                        line.requiredDeliveryDate && '要求交期 ' + line.requiredDeliveryDate.slice(0, 10)].filter(Boolean).join(' · ') }}</p>
                    <el-alert v-if="sealed" title="暗标询价截止后才能比价" type="info" :closable="false" />
                    <el-alert v-else-if="failed" title="报价加载失败，请刷新重试" type="error" :closable="false" />
                    <template v-else-if="offers.length">
                        <el-alert v-if="withdrawnCount && !activeOffers.length" :title="`${withdrawnCount} 份报价均已撤回，当前没有可参与比价的有效报价`" type="warning" :closable="false" />
                        <template v-if="activeOffers.length">
                            <el-alert v-if="withdrawnCount" :title="`${withdrawnCount} 份已撤回报价已排除，不参与本次比价`" type="info" :closable="false" />
                        <el-alert v-if="scopeNeedsReview" title="加工范围存在差异或未填写，请核对后再定标" type="warning" :closable="false" />
                        <section v-if="priceSummary" class="price-summary" aria-label="价格分析">
                            <div class="summary-heading"><strong>含税到厂价格分析</strong><small>{{ priceSummary.count }} 份可计算金额的报价</small></div>
                            <div class="summary-grid">
                                <div class="summary-card"><span>最低报价</span><strong>{{ money(priceSummary.lowest.deliveredTotal) }}</strong><small>{{ priceSummary.lowest.supplierName }}</small></div>
                                <div class="summary-card"><span>最高报价</span><strong>{{ money(priceSummary.highest.deliveredTotal) }}</strong><small>{{ priceSummary.highest.supplierName }}</small></div>
                                <div class="summary-card"><span>平均报价</span><strong>{{ money(priceSummary.average) }}</strong><small>按可计算金额的报价统计</small></div>
                                <div class="summary-card"><span>最高与最低价差</span><strong>{{ money(priceSummary.spread) }}</strong><small>占最高报价 {{ priceSummary.spreadPercent.toFixed(1) }}%</small></div>
                            </div>
                            <p v-if="scopeNeedsReview" class="summary-note">加工范围存在差异或未填写，以上仅为报价金额统计，不代表实际采购成本排名。</p>
                        </section>
                        <div class="matrix" tabindex="0" aria-label="厂商报价对比">
                            <table>
                                <thead><tr><th scope="col">比较项目</th>
                                    <th v-for="offer in activeOffers" :key="offer.id" scope="col" :class="{ picked: winner === offer.id }">
                                        <label v-if="canAward"><input v-model="winner" type="radio" name="winning-offer"
                                            :value="offer.id" :disabled="saving" /><span class="supplier-heading"><strong>{{ offer.supplierName }}</strong><small>{{ offer.quoteNumber }} · V{{ offer.version }}</small></span></label>
                                        <span v-else class="supplier-heading"><strong>{{ offer.supplierName }}</strong><small>{{ offer.quoteNumber }} · V{{ offer.version }}</small></span>
                                    </th>
                                </tr></thead>
                                <tbody><tr v-for="row in comparison" :key="row.label">
                                    <th scope="row">{{ row.label }}</th>
                                    <td v-for="(offer, index) in activeOffers" :key="offer.id" :class="{ picked: winner === offer.id }">
                                        <template v-if="row.files">
                                            <ProcurementAttachment v-for="file in offer.attachments" :key="file.id" :file="file" />
                                            <span v-if="!offer.attachments.length">—</span>
                                        </template>
                                        <strong v-else-if="row.total">{{ row.values?.[index] }}
                                            <small v-if="priceSummary?.lowest.id === offer.id" class="lowest">最低</small>
                                        </strong>
                                        <strong v-else-if="row.difference" class="price-difference">{{ row.values?.[index] }}</strong>
                                        <el-tag v-else-if="row.label === '报价有效状态' || row.label === '交期评估'"
                                            size="small"
                                            :type="row.label === '报价有效状态'
                                                ? (row.values?.[index] === '报价有效' ? 'success' : row.values?.[index] === '报价已过期' ? 'danger' : 'warning')
                                                : (row.values?.[index] === '按期交付' || row.values?.[index]?.startsWith('提前') ? 'success' : row.values?.[index]?.startsWith('延期') || row.values?.[index] === '交期格式异常' ? 'danger' : row.values?.[index] === '未提供交期' ? 'warning' : 'info')">
                                            {{ row.values?.[index] || '—' }}
                                        </el-tag>
                                        <template v-else>{{ row.values?.[index] || '—' }}</template>
                                    </td>
                                </tr></tbody>
                            </table>
                        </div>
                        <form v-if="canAward" class="decision" @submit.prevent="confirm">
                            <h3>定标决策 <small>{{ chosen?.supplierName || '请在表头选择厂商' }}</small></h3>
                            <p v-if="chosen" class="decision-hint">含税到厂金额：{{ money(chosen.deliveredTotal) }} · {{ deliveryAssessment(chosen) }} · {{ validityAssessment(chosen) }}</p>
                            <p v-else class="decision-hint">选择供应商后，请综合价格、交期、加工范围填写定标理由。</p>
                            <div><el-input v-model="reason" aria-label="定标理由" placeholder="填写定标理由，如价格、交期或加工能力" maxlength="1000" />
                                <el-button type="primary" native-type="submit" :disabled="!chosen || !reason.trim()" :loading="saving">确认定标</el-button></div>
                        </form>
                        </template>
                        <el-empty v-else :image-size="60" description="报价均已撤回，暂无有效报价" />
                    </template>
                    <el-empty v-else-if="!loading" :image-size="60" description="此产品暂无有效报价" />
                </template>
                <el-empty v-else description="此询价单暂无产品" />
            </article>
        </section>
        <el-empty v-else :image-size="64" :description="loading || listing ? '正在加载询价单…' : failed ? '询价单加载失败，请刷新重试' : listFailed ? '询价单暂不可用' : '暂无询价单'" />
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
