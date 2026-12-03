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
const canAward = computed(() => line.value && !line.value.awarded && !detail.value?.voidedAt && !sealed.value);
const chosen = computed(() => offers.value.find((offer) => offer.id === winner.value));
const comparison = computed(() =>
    offers.value.length
        ? [
              { label: '加工范围', values: offers.value.map((o) => o.scope) },
              { label: '原始未税单价', values: offers.value.map((o) => o.netPrice + ' 元/' + o.unit) },
              { label: '税率', values: offers.value.map((o) => o.taxRate + '%') },
              { label: '含税运费', values: offers.value.map((o) => money(o.freight)) },
              { label: '含税到厂金额', total: true, values: offers.value.map((o) => money(o.deliveredTotal)) },
              { label: '交货日期', values: offers.value.map((o) => o.deliveryDate?.slice(0, 10)) },
              {
                  label: '有效至',
                  values: offers.value.map((o) => (o.validUntil ? dayjs(o.validUntil).format('YYYY-MM-DD HH:mm') : '')),
              },
              { label: '报价单号 / 版本', values: offers.value.map((o) => o.quoteNumber + ' · V' + o.version) },
              { label: '附件', files: true },
          ]
        : []
);
const differentScopes = computed(() => new Set(offers.value.map((o) => o.scope)).size > 1);
async function confirm() {
    if (saving.value || !canAward.value) return;
    if (!winner.value || !reason.value.trim()) {
        ElMessage.warning('请选择厂商报价并填写定标理由');
        return;
    }
    saving.value = true;
    try {
        const decision = await purchaseInquiries.award(winner.value, reason.value.trim());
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
                        <el-alert v-if="differentScopes" title="加工范围不同，请核对材料费用后再定标" type="warning" :closable="false" />
                        <div class="matrix" tabindex="0" aria-label="厂商报价对比">
                            <table>
                                <thead><tr><th scope="col">比较项目</th>
                                    <th v-for="offer in offers" :key="offer.id" scope="col" :class="{ picked: winner === offer.id }">
                                        <label v-if="canAward"><input v-model="winner" type="radio" name="winning-offer"
                                            :value="offer.id" :disabled="saving" />{{ offer.supplierName }}</label>
                                        <template v-else>{{ offer.supplierName }}</template>
                                    </th>
                                </tr></thead>
                                <tbody><tr v-for="row in comparison" :key="row.label">
                                    <th scope="row">{{ row.label }}</th>
                                    <td v-for="(offer, index) in offers" :key="offer.id" :class="{ picked: winner === offer.id }">
                                        <template v-if="row.files">
                                            <ProcurementAttachment v-for="file in offer.attachments" :key="file.id" :file="file" />
                                            <span v-if="!offer.attachments.length">—</span>
                                        </template>
                                        <strong v-else-if="row.total">{{ row.values?.[index] }}
                                            <small v-if="offer.isLowest" class="lowest">最低</small>
                                        </strong>
                                        <template v-else>{{ row.values?.[index] || '—' }}</template>
                                    </td>
                                </tr></tbody>
                            </table>
                        </div>
                        <form v-if="canAward" class="decision" @submit.prevent="confirm">
                            <h3>定标 <small>{{ chosen?.supplierName || '请在表头选择厂商' }}</small></h3>
                            <div><el-input v-model="reason" aria-label="定标理由" placeholder="填写定标理由，如价格、交期或加工能力" maxlength="1000" />
                                <el-button type="primary" native-type="submit" :disabled="!chosen || !reason.trim()" :loading="saving">确认定标</el-button></div>
                        </form>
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
.comparison { min-width: 0; }
.product-heading, .decision div { display: flex; align-items: center; gap: 10px; }
.facts { margin: 6px 0 14px; }
.matrix { overflow-x: auto; margin: 12px 0; border: 1px solid var(--app-border); border-radius: 8px; }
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
