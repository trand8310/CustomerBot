<script setup lang="ts">
import { computed, onActivated, ref, watch } from 'vue';
import dayjs from 'dayjs';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { VxeColumn, VxeTable } from 'vxe-table';
import { purchaseInquiries, type Inquiry, type Quote } from '../../api/procurement-workflow';
import { money } from '../../api/procurement';
import { downloadProcurementAttachment } from '../../composables/procurement-files';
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
async function searchInquiries(keyword = '') {
    const id = ++searchRequest;
    try {
        const result = await purchaseInquiries.list({ SkipCount: 0, MaxResultCount: 20, Keyword: keyword });
        if (id === searchRequest) candidates.value = result.items;
    } catch {
        if (id === searchRequest) candidates.value = [];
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
        lineId.value = result.lines.find((item) => item.id === preferredLine)?.id ?? result.lines[0]?.id;
        await loadComparison();
    } catch {
        if (ticket === detailRequest) failed.value = true;
    } finally {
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
        if (name === 'compare-offers') void loadInquiry(Number(id) || undefined, Number(line) || undefined);
    },
    { immediate: true }
);
onActivated(searchInquiries);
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
              { label: '报价版本', values: offers.value.map((o) => 'V' + o.version) },
              { label: '附件', files: true },
          ]
        : []
);
const differentScopes = computed(() => new Set(offers.value.map((o) => o.scope)).size > 1);
async function confirm() {
    if (saving.value) return;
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
    <ProcurementPanel v-loading="loading">
        <template #actions>
            <el-select
                v-model="inquiryId"
                filterable
                remote
                :remote-method="searchInquiries"
                placeholder="搜索并选择询价单"
                style="width: 270px"
                @change="(id) => loadInquiry(id)">
                <el-option v-for="item in candidates" :key="item.id" :value="item.id" :label="item.title" />
                <el-option
                    v-if="detail && !candidates.some((item) => item.id === detail?.id)"
                    :value="detail.id"
                    :label="detail.title" />
            </el-select>
            <el-select
                v-model="lineId"
                filterable
                placeholder="选择询价明细"
                style="width: 180px"
                @change="loadComparison">
                <el-option
                    v-for="item in detail?.lines"
                    :key="item.id"
                    :value="item.id"
                    :label="item.productName + ' · ' + item.specification" />
            </el-select>
            <el-button v-if="detail" @click="loadComparison">刷新</el-button>
        </template>
        <el-alert v-if="failed" title="比价数据加载失败" type="error" :closable="false" />
        <el-alert v-else-if="sealed" title="暗标询价截止后才能比价" type="info" :closable="false" />
        <el-empty v-else-if="!line && !loading" description="请选择要比价的询价明细" />
        <template v-else-if="line">
            <p>
                <strong>{{ line.productName }}</strong>
                · {{ line.material }} · {{ line.specification }} · 需求 {{ line.quantity }} {{ line.unit }}
            </p>
            <el-alert
                v-if="differentScopes"
                title="加工范围不同，请核对材料费用后再定标"
                type="warning"
                :closable="false" />
            <VxeTable border size="small" :data="comparison" empty-text="此明细暂无有效报价">
                <VxeColumn field="label" title="比较项目" width="155" />
                <VxeColumn v-for="(offer, index) in offers" :key="offer.id" :title="offer.supplierName" min-width="155">
                    <template #default="{ row }">
                        <template v-if="row.files">
                            <el-button
                                v-for="file in offer.attachments"
                                :key="file.id"
                                link
                                type="primary"
                                @click="downloadProcurementAttachment(file.id)">
                                {{ file.fileName }}
                            </el-button>
                        </template>
                        <strong v-else-if="row.total" :class="{ lowest: offer.isLowest }">
                            {{ row.values[index] }}
                        </strong>
                        <span v-else>{{ row.values[index] }}</span>
                    </template>
                </VxeColumn>
            </VxeTable>
            <el-tag v-if="detail?.voidedAt" type="danger">已作废</el-tag>
            <el-tag v-else-if="line.awarded" type="success">已定标</el-tag>
            <form v-else-if="offers.length && !detail?.voidedAt" class="business-form" @submit.prevent="confirm">
                <h3>定标</h3>
                <div class="fields">
                    <label class="field">
                        <span class="field-caption">选用报价</span>
                        <el-select v-model="winner" placeholder="选择厂商">
                            <el-option
                                v-for="offer in offers"
                                :key="offer.id"
                                :value="offer.id"
                                :label="offer.supplierName + ' · ' + money(offer.deliveredTotal)" />
                        </el-select>
                    </label>
                    <label class="field">
                        <span class="field-caption">定标理由</span>
                        <el-input v-model="reason" placeholder="填写价格、交期或加工能力等依据" maxlength="1000" />
                    </label>
                </div>
                <div class="form-actions">
                    <el-button type="primary" native-type="submit" :loading="saving">确认定标</el-button>
                </div>
            </form>
        </template>
    </ProcurementPanel>
</template>
<style scoped>
.lowest {
    color: var(--el-color-success-dark-2);
}
</style>
