<script setup lang="ts">
import { VxeColumn, VxeTable } from 'vxe-table';
import dayjs from 'dayjs';
import { computed, onActivated, ref, watch } from 'vue';
import { purchaseInquiries, supplierQuotes, type ProcurementDashboard } from '../../api/procurement-workflow';
import { useRouter } from 'vue-router';
import { useNavigationStore } from '../../store/navigation';
import { hasSupplierRole, permitted, state, t } from '../../api';
import DashboardChart from '../../components/dashboard-chart/dashboard-chart.vue';

const supplierAccount = hasSupplierRole();
const router = useRouter();
const navigation = useNavigationStore();
const shortcuts = computed(() =>
    navigation.pages.filter((page) => {
        const permission = router.resolve({ name: page.page }).meta.permission;
        return page.page !== 'home' && page.menu !== false && (!permission || permitted(String(permission)));
    })
);

const canSeeProcurement = computed(() =>
    supplierAccount ? !!state.supplierAccess : permitted('Pages.PurchaseInquiries')
);
const dashboard = ref<ProcurementDashboard>();
const loading = ref(false);
const failed = ref(false);
async function loadDashboard() {
    if (!canSeeProcurement.value || loading.value) return;
    loading.value = true;
    try {
        dashboard.value = await (supplierAccount ? supplierQuotes : purchaseInquiries).dashboard();
        failed.value = false;
    } catch {
        dashboard.value = undefined;
        failed.value = true;
    } finally {
        loading.value = false;
    }
}
watch(canSeeProcurement, loadDashboard);
onActivated(loadDashboard);

const distribution = computed(() => [
    { name: supplierAccount ? '待我报价' : '待收报价', value: dashboard.value?.waiting ?? 0 },
    { name: supplierAccount ? '已报价' : '待比价定标', value: dashboard.value?.quoted ?? 0 },
    { name: '已定标', value: dashboard.value?.awarded ?? 0 },
    { name: '已截止或不参与', value: dashboard.value?.closed ?? 0 },
]);
const listRoute = supplierAccount ? 'supplier-inquiries' : 'purchase-inquiries';
</script>
<template>
    <div class="dashboard">
        <section v-if="shortcuts.length" class="panel shortcuts">
            <h2 class="card-heading">{{ t('QuickAccess', '常用入口') }}</h2>
            <div class="shortcut-list">
                <router-link v-for="page in shortcuts" :key="page.page" :to="{ name: page.page }">
                    <i :class="['fa-solid', page.icon]" aria-hidden="true"></i>
                    {{ page.titleKey ? t(page.titleKey, page.title) : page.title }}
                </router-link>
            </div>
        </section>

        <el-alert
            v-if="supplierAccount && !canSeeProcurement"
            title="当前账号尚未关联厂商。"
            :closable="false"
            type="info" />
        <template v-if="canSeeProcurement">
            <section class="panel inbox" v-loading="loading">
                <header class="card-heading">
                    <h2>{{ supplierAccount ? '最新待报价询价' : '最新待跟进询价' }}</h2>
                    <router-link :to="{ name: listRoute }">
                        查看全部
                        <i class="fa-solid fa-angle-right" aria-hidden="true"></i>
                    </router-link>
                </header>
                <VxeTable
                    border
                    size="small"
                    :data="dashboard?.pending ?? []"
                    :empty-text="failed ? '待办加载失败' : '暂无待处理询价'"
                    show-overflow>
                    <VxeColumn title="询价单号" min-width="200">
                        <template #default="{ row }">
                            <router-link :to="{ name: listRoute, query: { id: row.inquiryId } }">
                                {{ row.number }}
                            </router-link>
                        </template>
                    </VxeColumn>
                    <VxeColumn field="title" title="询价主题" min-width="180" />
                    <VxeColumn field="productName" title="产品" min-width="130" />
                    <VxeColumn title="发询日期" width="125">
                        <template #default="{ row }">{{ dayjs(row.issuedAt).format('YYYY-MM-DD') }}</template>
                    </VxeColumn>
                    <VxeColumn title="报价截止" width="165">
                        <template #default="{ row }">{{ dayjs(row.closesAt).format('YYYY-MM-DD HH:mm') }}</template>
                    </VxeColumn>
                    <VxeColumn title="状态" width="110">
                        <template #default="{ row }">
                            <el-tag size="small" :type="row.quoted ? 'primary' : 'warning'">
                                {{ row.quoted ? '待比价定标' : supplierAccount ? '待我报价' : '待收报价' }}
                            </el-tag>
                        </template>
                    </VxeColumn>
                </VxeTable>
                <el-button v-if="failed" class="retry" @click="loadDashboard">重新加载</el-button>
            </section>
            <div v-if="dashboard" class="chart-grid">
                <DashboardChart title="近 7 天询报价趋势" :trend="dashboard.trend" />
                <DashboardChart title="询价明细状态分布" :distribution="distribution" />
            </div>
        </template>
    </div>
</template>
<style scoped>
.dashboard,
.chart-grid {
    display: grid;
    gap: 16px;
    min-width: 0;
}
.dashboard > *,
.chart-grid > * {
    min-width: 0;
}
.chart-grid {
    grid-template-columns: minmax(0, 3fr) minmax(0, 2fr);
}
.retry {
    margin-top: 12px;
}
.inbox header {
    display: flex;
    align-items: center;
    justify-content: space-between;
}
.inbox h2 {
    margin: 0;
    font-size: 16px;
}
.inbox header a {
    color: var(--app-accent);
    font-size: 13px;
    font-weight: 500;
}
@media (max-width: 850px) {
    .chart-grid {
        grid-template-columns: minmax(0, 1fr);
    }
}
.shortcuts h2 {
    margin: 0;
    font-size: 16px;
}
.shortcut-list {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 180px), 1fr));
    gap: 12px;
}
.shortcut-list a {
    display: inline-flex;
    align-items: center;
    gap: 10px;
    padding: 14px 16px;
    color: var(--app-text);
    border: 1px solid var(--app-border);
    border-radius: 4px;
}
.shortcut-list a:hover {
    color: var(--app-accent);
    background: var(--el-color-primary-light-9);
    text-decoration: none;
}
.shortcut-list i {
    display: grid;
    place-items: center;
    width: 34px;
    height: 34px;
    border-radius: 6px;
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
}
</style>
