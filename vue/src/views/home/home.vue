<script setup lang="ts">
import { computed, onActivated, ref } from 'vue';
import { useRouter, type RouteLocationRaw } from 'vue-router';
import dayjs from 'dayjs';
import DashboardChart from '../../components/dashboard-chart/dashboard-chart.vue';
import { hasSupplierRole, permitted, state } from '../../api';
import {
    purchaseInquiries,
    supplierQuotes,
    type Inquiry,
    type ProcurementDashboard,
} from '../../api/procurement-workflow';

const router = useRouter();
const supplier = computed(() => hasSupplierRole());
const allowed = computed(() => (supplier.value ? !!state.supplierAccess : permitted('Pages.Administration.PurchaseInquiries')));
const api = computed(() => (supplier.value ? supplierQuotes : purchaseInquiries));
const summary = ref<ProcurementDashboard>();
const candidates = ref<Inquiry[]>([]);
const detail = ref<Inquiry>();
const inquiryId = ref<number>();
const lineId = ref<number>();
const loading = ref(false);
const searching = ref(false);
const detailLoading = ref(false);
const dashboardFailed = ref(false);
const searchFailed = ref(false);
const detailFailed = ref(false);
let searchTicket = 0;
let detailTicket = 0;
let dashboardTicket = 0;

const selectedLine = computed(() => detail.value?.lines.find((line) => line.id === lineId.value));
const inquiryRoute = computed(() => (supplier.value ? 'supplier-inquiries' : 'purchase-inquiries'));
function target(name: string, query: Record<string, number> = {}): RouteLocationRaw {
    return { name, query };
}
function canOpen(name: string) {
    if (!router.hasRoute(name)) return false;
    const permission = router.resolve({ name }).meta.permission;
    return !permission || permitted(String(permission));
}
function inquiryTarget() {
    return target(inquiryRoute.value, detail.value ? { id: detail.value.id } : {});
}
function compareTarget() {
    const query: Record<string, number> = {};
    if (detail.value) query.inquiry = detail.value.id;
    if (selectedLine.value) query.line = selectedLine.value.id;
    return target('compare-offers', query);
}
function archiveTarget() {
    return target('award-archive', selectedLine.value ? { line: selectedLine.value.id } : {});
}

const workflow = computed(() => {
    if (supplier.value && !allowed.value) return [];
    const steps = supplier.value
        ? [
              { title: '接收询价', hint: '打开受邀询价，核对规格、数量和截止时间。', route: 'supplier-inquiries' },
              { title: '提交报价', hint: '进入询价明细，填写价格和交期后提交。', route: 'supplier-inquiries' },
              { title: '跟踪报价', hint: '在报价记录中查看已提交的报价和版本。', route: 'supplier-offers' },
              { title: '确认接单', hint: '收到定标结果后，在对应询价明细中确认接单。', route: 'supplier-inquiries' },
          ]
        : [
              { title: '准备资料', hint: '核对本次询价使用的产品资料。', route: 'product-catalog' },
              { title: '发起询价', hint: '填写采购需求，选择受邀厂商并发布。', route: 'issue-inquiry' },
              { title: '跟进报价', hint: '查看厂商提交的报价及更新记录。', route: 'offer-history' },
              { title: '比价定标', hint: '按产品明细比较报价，选定厂商。', route: 'compare-offers' },
              { title: '查看接单', hint: '在定标记录中查看厂商确认接单的情况。', route: 'award-archive' },
          ];
    return steps.filter((step) => canOpen(step.route));
});

const stats = computed(() => [
    {
        label: supplier.value ? '待我报价' : '待收报价',
        value: summary.value?.waiting,
        color: 'amber',
        icon: 'fa-hourglass-half',
        name: inquiryRoute.value,
    },
    {
        label: supplier.value ? '已报价' : '待比价定标',
        value: summary.value?.quoted,
        color: 'blue',
        icon: supplier.value ? 'fa-file-invoice-dollar' : 'fa-scale-balanced',
        name: supplier.value ? 'supplier-offers' : 'compare-offers',
    },
    {
        label: '已定标',
        value: summary.value?.awarded,
        color: 'green',
        icon: 'fa-award',
        name: supplier.value ? 'supplier-inquiries' : 'award-archive',
    },
    {
        label: '已截止或不参与',
        value: summary.value?.closed,
        color: 'gray',
        icon: 'fa-box-archive',
        name: inquiryRoute.value,
    },
]);
const distribution = computed(() => stats.value.map((stat) => ({ name: stat.label, value: stat.value ?? 0 })));
const lineStatus = computed(() => {
    const inquiry = detail.value;
    const line = selectedLine.value;
    if (!inquiry || !line) return '';
    if (inquiry.voidedAt) return '已作废';
    if (line.award?.acceptedAt) return '已接单';
    if (line.award) return supplier.value ? '已中标 · 待确认接单' : '已定标 · 待厂商确认';
    if (line.awarded) return '已定标';
    const open = !inquiry.closedAt && dayjs(inquiry.closesAt).isAfter(dayjs());
    if (supplier.value && line.invitations.some((invite) => invite.declinedAt)) return '不参与';
    if (!supplier.value && inquiry.sealedBids && open) return '暗标询价中 · 截止后比价';
    if (line.invitations.some((invite) => invite.quote && !invite.quote.isWithdrawn))
        return supplier.value ? '已报价' : '已有有效报价';
    if (supplier.value && line.invitations.some((invite) => invite.quote?.isWithdrawn)) return '已撤回';
    return open ? (supplier.value ? '待报价' : '询价中 · 待报价') : '已截止';
});
async function loadDashboard() {
    if (!allowed.value) return;
    const ticket = ++dashboardTicket;
    loading.value = true;
    dashboardFailed.value = false;
    try {
        const result = await api.value.dashboard();
        if (ticket === dashboardTicket) summary.value = result;
    } catch {
        if (ticket === dashboardTicket) {
            summary.value = undefined;
            dashboardFailed.value = true;
        }
    } finally {
        if (ticket === dashboardTicket) loading.value = false;
    }
}
async function searchInquiries(keyword = '') {
    if (!allowed.value) return;
    const ticket = ++searchTicket;
    searching.value = true;
    searchFailed.value = false;
    try {
        const result = await api.value.list({ SkipCount: 0, MaxResultCount: 20, Keyword: keyword });
        if (ticket === searchTicket) candidates.value = result.items;
    } catch {
        if (ticket === searchTicket) {
            candidates.value = [];
            searchFailed.value = true;
        }
    } finally {
        if (ticket === searchTicket) searching.value = false;
    }
}
async function loadDetail(id?: number, preferredLine?: number) {
    const ticket = ++detailTicket;
    inquiryId.value = id;
    detail.value = undefined;
    lineId.value = undefined;
    detailFailed.value = false;
    detailLoading.value = false;
    if (!id || !allowed.value) return;
    detailLoading.value = true;
    try {
        const result = await api.value.get(id);
        if (ticket !== detailTicket) return;
        detail.value = result;
        lineId.value = result.lines.find((line) => line.id === preferredLine)?.id ?? result.lines[0]?.id;
    } catch {
        if (ticket === detailTicket) detailFailed.value = true;
    } finally {
        if (ticket === detailTicket) detailLoading.value = false;
    }
}
function refresh() {
    if (!allowed.value) return;
    void loadDashboard();
    void searchInquiries();
    if (inquiryId.value) void loadDetail(inquiryId.value, lineId.value);
}
onActivated(refresh);
</script>

<template>
    <div class="workbench">
        <header class="page-header">
            <h1>{{ supplier ? '厂商询价概览' : '采购询价概览' }}</h1>
            <div v-if="allowed" class="actions">
                <el-button :loading="loading" @click="refresh">刷新</el-button>
                <router-link v-if="!supplier && canOpen('issue-inquiry')" class="primary" :to="target('issue-inquiry')">
                    <i class="fa-solid fa-plus" aria-hidden="true"></i>
                    发起询价
                </router-link>
            </div>
        </header>
        <el-alert
            v-if="!allowed"
            :title="supplier ? '当前账号尚未关联厂商。' : '当前账号没有询价管理权限。'"
            type="info"
            :closable="false" />
        <template v-else>
            <section class="metrics" v-loading="loading" aria-label="业务统计">
                <div v-for="stat in stats" :key="stat.label" class="metric">
                    <span>{{ stat.label }}</span>
                    <i class="metric-icon fa-solid" :class="[stat.icon, stat.color]" aria-hidden="true"></i>
                    <strong>{{ stat.value ?? '—' }}</strong>
                    <router-link
                        v-if="canOpen(stat.name)"
                        :to="target(stat.name)"
                        :aria-label="'查看' + stat.label + '相关业务'"></router-link>
                </div>
            </section>
            <el-alert
                v-if="dashboardFailed"
                title="业务统计加载失败，请点击刷新重试。"
                type="warning"
                :closable="false" />
            <div class="columns inquiry-panels">
                <section class="panel">
                    <header>
                        <h2>{{ supplier ? '待我报价' : '待跟进询价' }}</h2>
                        <router-link v-if="canOpen(inquiryRoute)" :to="target(inquiryRoute)">查看全部</router-link>
                    </header>
                    <ul v-if="summary?.pending.length" class="pending">
                        <li v-for="(item, index) in summary.pending" :key="item.inquiryId + '-' + index">
                            <div>
                                <small>{{ item.number }}</small>
                                <h3>{{ item.title }}</h3>
                                <small>
                                    {{ item.productName }} · 截止 {{ dayjs(item.closesAt).format('MM-DD HH:mm') }}
                                </small>
                            </div>
                            <el-tag size="small" effect="plain" :type="item.quoted ? 'primary' : 'warning'">
                                {{
                                    item.quoted
                                        ? supplier
                                            ? '已报价'
                                            : '待比价定标'
                                        : supplier
                                          ? '待我报价'
                                          : '待收报价'
                                }}
                            </el-tag>
                            <router-link
                                v-if="canOpen(inquiryRoute)"
                                :to="target(inquiryRoute, { id: item.inquiryId })"
                                :aria-label="'处理询价 ' + item.number">
                                处理
                            </router-link>
                        </li>
                    </ul>
                    <el-empty
                        v-else
                        :description="dashboardFailed ? '待办加载失败' : loading ? '正在加载' : '暂无待处理询价'"
                        :image-size="64" />
                </section>
                <section class="panel lookup" v-loading="detailLoading">
                    <header><h2>继续处理询价</h2></header>
                    <div class="fields">
                        <label>
                            询价单
                            <el-select
                                v-model="inquiryId"
                                aria-label="询价单"
                                filterable
                                remote
                                clearable
                                :remote-method="searchInquiries"
                                :loading="searching"
                                placeholder="搜索单号或主题"
                                @change="(id) => loadDetail(id)">
                                <el-option
                                    v-for="item in candidates"
                                    :key="item.id"
                                    :value="item.id"
                                    :label="item.number + ' · ' + item.title" />
                                <el-option
                                    v-if="detail && !candidates.some((item) => item.id === detail?.id)"
                                    :value="detail.id"
                                    :label="detail.number + ' · ' + detail.title" />
                            </el-select>
                        </label>
                        <label>
                            产品明细
                            <el-select
                                v-model="lineId"
                                aria-label="产品明细"
                                :disabled="!detail"
                                placeholder="选择产品明细"
                                filterable>
                                <el-option
                                    v-for="line in detail?.lines ?? []"
                                    :key="line.id"
                                    :value="line.id"
                                    :label="line.productName + ' · ' + line.specification" />
                            </el-select>
                        </label>
                        <p v-if="searchFailed || detailFailed" role="alert">
                            {{ detailFailed ? '明细加载失败，请重新选择或刷新。' : '搜索失败，请重试。' }}
                        </p>
                        <template v-if="detail">
                            <div class="detail-status">
                                <el-tag v-if="lineStatus" size="small" effect="plain">{{ lineStatus }}</el-tag>
                                <small>截止 {{ dayjs(detail.closesAt).format('YYYY-MM-DD HH:mm') }}</small>
                            </div>
                            <div class="detail-actions">
                                <router-link v-if="canOpen(inquiryRoute)" :to="inquiryTarget()">打开询价</router-link>
                                <router-link v-if="selectedLine && canOpen('compare-offers')" :to="compareTarget()">
                                    逐项比价
                                </router-link>
                                <router-link v-if="selectedLine && canOpen('award-archive')" :to="archiveTarget()">
                                    查看定标
                                </router-link>
                            </div>
                        </template>
                    </div>
                </section>
            </div>
            <div v-if="summary" class="columns" aria-label="询价统计图表">
                <DashboardChart title="近七天询价与报价趋势" :trend="summary.trend" />
                <DashboardChart title="询价明细状态分布" :distribution="distribution" />
            </div>
        </template>
        <section v-if="workflow.length" class="panel guide">
            <header>
                <h2>{{ supplier ? '厂商操作流程' : '采购操作流程' }}</h2>
            </header>
            <ol class="workflow-steps">
                <li v-for="(step, index) in workflow" :key="step.title">
                    <router-link :to="{ name: step.route }">
                        <span class="step-number" aria-hidden="true">{{ index + 1 }}</span>
                        <strong>{{ step.title }}</strong>
                        <span class="step-hint">{{ step.hint }}</span>
                    </router-link>
                </li>
            </ol>
        </section>
    </div>
</template>

<style scoped>
.guide {
    container-type: inline-size;
}
.workflow-steps {
    display: flex;
    list-style: none;
    padding: 18px 20px;
    margin: 0;
}
.workflow-steps li {
    flex: 1;
    min-width: 0;
    position: relative;
}
.workflow-steps li:not(:last-child)::before {
    content: '';
    position: absolute;
    top: 14px;
    left: 28px;
    right: 0;
    border-top: 1px solid var(--app-border);
}
.workflow-steps a {
    position: relative;
    display: grid;
    gap: 7px;
    padding-inline-end: 14px;
    text-decoration: none;
}
.step-number {
    display: grid;
    place-items: center;
    width: 28px;
    height: 28px;
    border-radius: 50%;
    background: #edf3fd;
    color: var(--app-accent);
    font-weight: 650;
}
.workflow-steps a:hover strong,
.workflow-steps a:focus-visible strong {
    text-decoration: underline;
}
.step-hint {
    color: var(--app-muted);
    font-size: 12px;
    line-height: 1.6;
}
@container (max-width: 680px) {
    .workflow-steps {
        flex-direction: column;
    }
    .workflow-steps a {
        grid-template-columns: 28px 1fr;
        align-items: center;
        gap: 3px 12px;
    }
    .workflow-steps li + li {
        padding-top: 12px;
    }
    .step-hint {
        grid-column: 2;
    }
    .workflow-steps li:not(:last-child)::before {
        left: 14px;
        right: auto;
        top: 24px;
        bottom: -14px;
        border: 0;
        border-left: 1px solid var(--app-border);
    }
}
.workbench {
    --card-gap: clamp(10px, 1.3vw, 20px);
    display: grid;
    gap: clamp(16px, 2vw, 24px);
    color: var(--app-text);
}
.page-header,
.actions,
.panel header,
.detail-status,
.detail-actions {
    display: flex;
    align-items: center;
    gap: 12px;
    flex-wrap: wrap;
}
.page-header,
.panel header {
    justify-content: space-between;
}
.page-header {
    padding: 4px 0;
}
h1,
h2,
h3,
p,
ul {
    margin: 0;
}
h1 {
    font-size: clamp(22px, 2vw, 28px);
}
h2 {
    font-size: 16px;
}
h3 {
    margin: 4px 0;
    font-size: 14px;
}
small {
    color: var(--app-muted);
    font-size: 12px;
}
a {
    color: var(--app-accent);
    font-size: 13px;
}
.primary {
    background: var(--app-accent);
    color: white;
    padding: 8px 14px;
    border-radius: 5px;
}
.metric,
.panel {
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: 9px;
}
.metrics {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: var(--card-gap);
}
.metric {
    position: relative;
    padding: 18px 20px;
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 6px 10px;
    container-type: inline-size;
    overflow: hidden;
}
.metric > span {
    display: flex;
    align-items: center;
    gap: 8px;
    font-size: 13px;
    color: var(--app-muted);
}
.metric-icon {
    grid-area: 1 / 2 / span 2 / 3;
    align-self: center;
    display: grid;
    place-items: center;
    width: clamp(34px, 24cqi, 56px);
    aspect-ratio: 1;
    border-radius: 28%;
    font-size: clamp(20px, 13cqi, 32px);
}
.amber {
    color: #a56a16;
    background: #fff1d7;
}
.blue {
    color: #366abc;
    background: #eaf1ff;
}
.green {
    color: #25806c;
    background: #e1f4ec;
}
.gray {
    color: #63758b;
    background: #edf1f6;
}
.metric strong {
    font-size: 30px;
    line-height: 1.1;
    font-variant-numeric: tabular-nums;
}
.metric a {
    position: absolute;
    inset: 0;
    display: flex;
    align-items: flex-end;
    justify-content: flex-end;
    padding: 18px;
    color: var(--app-muted);
}
.metric a:hover,
.metric a:focus-visible {
    background: #3977d40a;
    color: var(--app-accent);
    outline-offset: -2px;
}
.columns {
    display: grid;
    grid-template-columns: minmax(0, 1.65fr) minmax(280px, 1fr);
    gap: var(--card-gap);
    align-items: start;
}
.inquiry-panels {
    align-items: stretch;
}
.panel {
    min-width: 0;
    overflow: hidden;
}
.panel header {
    min-height: 56px;
    padding: 0 20px;
    border-bottom: 1px solid var(--app-border);
}
.pending {
    list-style: none;
    padding: 0 20px;
}
.pending li {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 12px;
    padding: 14px 0;
}
.pending li + li {
    border-top: 1px solid var(--app-border);
}
.pending li > div {
    flex: 1 1 140px;
    overflow-wrap: anywhere;
}
.fields {
    display: grid;
    padding: 18px 20px;
    gap: 16px;
}
.fields label {
    display: grid;
    gap: 7px;
    font-size: 13px;
}
.fields p {
    color: var(--el-color-danger);
    font-size: 13px;
}
.detail-actions {
    padding-top: 12px;
    border-top: 1px solid var(--app-border);
}
@media (max-width: 850px) {
    .columns {
        grid-template-columns: minmax(0, 1fr);
    }
}
@media (max-width: 600px) {
    .metrics {
        grid-template-columns: repeat(2, minmax(0, 1fr));
    }
    .metric {
        padding: 14px;
    }
}
</style>
