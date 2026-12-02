<script setup lang="ts">
import { computed, onActivated, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage, ElMessageBox } from 'element-plus';
import { VxeColumn, VxeTable } from 'vxe-table';
import dayjs from 'dayjs';
import { state } from '../../api';
import {
    purchaseInquiries,
    supplierQuotes,
    type Inquiry,
    type InquiryChange,
    type InquiryLine,
} from '../../api/procurement-workflow';
import { useProcurementPage } from '../../composables/procurement-page';
import { downloadProcurementAttachment } from '../../composables/procurement-files';
import ProcurementPanel from '../procurement-panel/procurement-panel.vue';
import RowNumber from '../procurement-panel/row-number.vue';
import RecordOffer from '../../views/record-offer/record-offer.vue';

const props = defineProps<{ supplier?: boolean }>();
const route = useRoute(),
    router = useRouter();
const routeName = props.supplier ? 'supplier-inquiries' : 'purchase-inquiries';
const api = props.supplier ? supplierQuotes : purchaseInquiries;
const available = computed(() => !props.supplier || !!state.supplierAccess);
const { rows, page, total, keyword, loading, failed, pageSize, load, search } = useProcurementPage((query) =>
    available.value ? api.list(query) : Promise.resolve({ items: [], totalCount: 0 })
);
const detail = ref<Inquiry>();
const changes = ref<InquiryChange[]>([]);
const detailLoading = ref(false);
const detailFailed = ref(false);
const editing = ref<InquiryLine>();
const acting = ref(false);
const id = computed(() =>
    route.name === routeName && Number(route.query.id) > 0 ? Number(route.query.id) : undefined
);
let detailRequest = 0;
async function loadDetail() {
    const request = ++detailRequest;
    detail.value = undefined;
    changes.value = [];
    editing.value = undefined;
    detailFailed.value = false;
    detailLoading.value = !!id.value;
    if (!id.value || !available.value) {
        detailLoading.value = false;
        return;
    }
    try {
        const result = await api.get(id.value);
        if (request === detailRequest) detail.value = result;
        if (!props.supplier && request === detailRequest) changes.value = await purchaseInquiries.changes(id.value);
    } catch {
        if (request === detailRequest) detailFailed.value = true;
    } finally {
        if (request === detailRequest) detailLoading.value = false;
    }
}
const fieldLabels: Record<string, string> = {
    Title: '询价主题',
    ClosesAt: '报价截止',
    ClosedAt: '实际截止',
    VoidedAt: '作废时间',
    VoidReason: '作废理由',
    SealedBids: '报价方式',
    RequiresInvoice: '发票要求',
    DeliveryAddress: '送货地址',
    Notes: '询价说明',
    Lines: '产品明细与受邀厂商',
    Attachments: '询价附件',
};
function snapshot(change?: InquiryChange): Record<string, unknown> {
    try {
        return change ? JSON.parse(change.snapshotJson) : {};
    } catch {
        return {};
    }
}
function displayField(key: string, value: unknown): string {
    if (value === undefined || value === null || value === '') return '—';
    if (key === 'SealedBids') return value ? '暗标' : '明标';
    if (key === 'RequiresInvoice') return value ? '需要发票' : '无发票要求';
    if (key.endsWith('At')) return dayjs(String(value)).format('YYYY-MM-DD HH:mm');
    if (key === 'Attachments') return (value as string[]).join('、') || '—';
    if (key === 'Lines')
        return (
            (value as { ProductName: string; Quantity: number; Unit: string; Suppliers: string[] }[])
                .map((line) => `${line.ProductName} × ${line.Quantity} ${line.Unit}（${line.Suppliers.join('、')}）`)
                .join('；') || '—'
        );
    return String(value);
}
function changeRows(index: number) {
    const now = snapshot(changes.value[index]);
    const before = snapshot(changes.value[index + 1]);
    return Object.keys(fieldLabels)
        .filter((key) => JSON.stringify(now[key]) !== JSON.stringify(before[key]))
        .map((key) => ({
            label: fieldLabels[key],
            before: displayField(key, before[key]),
            after: displayField(key, now[key]),
        }));
}
watch(id, loadDetail);
onActivated(loadDetail);

function view(id?: number) {
    return router.push({ name: routeName, query: id ? { id } : {} });
}
function status(inquiry: Inquiry) {
    if (inquiry.voidedAt) return '已作废';
    if (inquiry.closedAt || !dayjs(inquiry.closesAt).isAfter(dayjs())) return '已截止';
    return '询价中';
}

async function voidInquiry(inquiry: Inquiry) {
    if (acting.value) return;
    acting.value = true;
    try {
        const { value } = await ElMessageBox.prompt('作废后停止报价和定标，原有记录会保留。', '作废询价', {
            inputPlaceholder: '请输入作废理由',
            inputValidator: (value) => (!!value?.trim() && value.length <= 1000) || '请输入作废理由（最多 1000 字）',
            confirmButtonText: '确认作废',
            type: 'warning',
        });
        await purchaseInquiries.void(inquiry.id, value.trim());
        ElMessage.success('询价已作废');
        await loadDetail();
    } catch {
        // Cancellation is silent. The API client reports request errors.
    } finally {
        acting.value = false;
    }
}
function canChange(line: InquiryLine) {
    return (
        state.supplierAccess?.canQuote &&
        detail.value &&
        status(detail.value) === '询价中' &&
        !line.awarded &&
        !line.invitations[0]?.declinedAt &&
        dayjs(detail.value?.closesAt).isAfter(dayjs())
    );
}
async function runAction(message: string, action: () => Promise<unknown>) {
    if (acting.value) return;
    acting.value = true;
    try {
        await ElMessageBox.confirm(message, '确认操作', { type: 'warning' });
        await action();
        ElMessage.success('操作成功');
        await loadDetail();
    } catch {
        // Cancellation is silent. The API client reports request errors.
    } finally {
        acting.value = false;
    }
}
</script>
<template>
    <ProcurementPanel v-if="!id">
        <template #actions>
            <el-input
                v-model="keyword"
                clearable
                placeholder="询价单号或主题"
                style="width: 210px"
                @keyup.enter="search"
                @clear="search" />
            <el-button :loading="loading" @click="search">搜索</el-button>
            <el-button @click="load">刷新</el-button>
            <el-button v-if="!supplier" type="primary" @click="router.push({ name: 'issue-inquiry' })">
                发起询价
            </el-button>
        </template>
        <el-alert v-if="!available" title="当前账号尚未关联厂商。" :closable="false" type="info" />
        <VxeTable
            v-else
            v-loading="loading"
            border
            size="small"
            :data="rows"
            :empty-text="failed ? '询价列表加载失败' : '暂无询价记录'">
            <RowNumber />
            <VxeColumn field="number" title="询价单号" min-width="250" show-overflow />
            <VxeColumn field="title" title="询价主题" min-width="180" show-overflow />
            <VxeColumn title="报价方式" width="95">
                <template #default="{ row }">{{ row.sealedBids ? '暗标' : '明标' }}</template>
            </VxeColumn>
            <VxeColumn title="发询时间" width="165">
                <template #default="{ row }">{{ dayjs(row.issuedAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn title="报价截止" width="165">
                <template #default="{ row }">{{ dayjs(row.closesAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn title="状态" width="100">
                <template #default="{ row }">
                    <el-tag
                        size="small"
                        :type="status(row) === '已作废' ? 'danger' : status(row) === '已截止' ? 'info' : 'success'">
                        {{ status(row) }}
                    </el-tag>
                </template>
            </VxeColumn>
            <VxeColumn title="操作" width="110">
                <template #default="{ row }">
                    <el-button link type="primary" @click="view(row.id)">查看明细</el-button>
                </template>
            </VxeColumn>
        </VxeTable>
        <el-pagination
            v-if="total"
            class="pager"
            v-model:current-page="page"
            :page-size="pageSize"
            :total="total"
            layout="total, prev, pager, next"
            @current-change="load" />
    </ProcurementPanel>
    <ProcurementPanel v-else v-loading="detailLoading">
        <template #actions>
            <el-button v-if="editing" @click="editing = undefined">返回明细</el-button>
            <el-button v-else @click="view()">返回列表</el-button>
            <el-button v-if="!editing" @click="loadDetail">刷新</el-button>
            <template v-if="!supplier && detail">
                <el-button
                    v-if="detail.canEdit"
                    :disabled="acting"
                    @click="router.push({ name: 'edit-inquiry', query: { id: detail.id } })">
                    修改
                </el-button>
                <el-button
                    v-if="detail.canDelete"
                    :disabled="acting"
                    @click="
                        runAction('确认删除这张尚未收到厂商响应的询价？', async () => {
                            await purchaseInquiries.delete(detail!.id);
                            await view();
                            await load();
                        })
                    ">
                    删除
                </el-button>
                <el-button
                    v-if="detail.canClose"
                    type="warning"
                    plain
                    :disabled="acting"
                    @click="
                        runAction('确认提前截止？供应商将无法再提交或撤回报价，已提交的报价仍可用于比价定标。', () =>
                            purchaseInquiries.close(detail!.id)
                        )
                    ">
                    提前截止
                </el-button>
                <el-button v-if="detail.canVoid" type="danger" plain :disabled="acting" @click="voidInquiry(detail)">
                    作废
                </el-button>
            </template>
        </template>
        <el-alert v-if="detailFailed" title="询价明细加载失败" :closable="false" type="error" />
        <RecordOffer v-if="editing && detail" :key="editing.id" :line="editing" @submitted="loadDetail" />
        <template v-else-if="detail">
            <h2 class="inquiry-title">{{ detail.title }}</h2>
            <el-descriptions :column="2" border>
                <el-descriptions-item label="询价单号">{{ detail.number }}</el-descriptions-item>
                <el-descriptions-item label="报价截止">
                    {{ dayjs(detail.closesAt).format('YYYY-MM-DD HH:mm') }}
                </el-descriptions-item>
                <el-descriptions-item label="状态">{{ status(detail) }}</el-descriptions-item>
                <el-descriptions-item v-if="detail.closedAt" label="实际截止时间">
                    {{ dayjs(detail.closedAt).format('YYYY-MM-DD HH:mm') }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.voidReason" label="作废理由">
                    {{ detail.voidReason }}
                </el-descriptions-item>
                <el-descriptions-item label="报价方式">{{ detail.sealedBids ? '暗标' : '明标' }}</el-descriptions-item>
                <el-descriptions-item label="发票要求">
                    {{ detail.requiresInvoice ? '需要发票' : '无发票要求' }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.deliveryAddress" label="送货地址">
                    {{ detail.deliveryAddress }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.notes" label="询价说明">{{ detail.notes }}</el-descriptions-item>
                <el-descriptions-item v-if="detail.attachments.length" label="询价附件">
                    <el-button
                        v-for="file in detail.attachments"
                        :key="file.id"
                        link
                        type="primary"
                        @click="downloadProcurementAttachment(file.id, supplier)">
                        {{ file.fileName }}
                    </el-button>
                </el-descriptions-item>
            </el-descriptions>
            <el-collapse v-if="!supplier && changes.length" class="inquiry-changes">
                <el-collapse-item title="变更记录" name="history">
                    <el-timeline>
                        <el-timeline-item
                            v-for="(change, index) in changes"
                            :key="change.id"
                            :timestamp="dayjs(change.at).format('YYYY-MM-DD HH:mm:ss')">
                            <strong>{{ change.actorName }} · {{ change.action }}</strong>
                            <el-table :data="changeRows(index)" size="small" border class="change-table">
                                <el-table-column prop="label" label="内容" width="145" />
                                <el-table-column prop="before" label="变更前" min-width="200" />
                                <el-table-column prop="after" label="变更后" min-width="200" />
                            </el-table>
                        </el-timeline-item>
                    </el-timeline>
                </el-collapse-item>
            </el-collapse>
            <VxeTable class="inquiry-lines" border size="small" :data="detail.lines">
                <RowNumber />
                <VxeColumn field="productName" title="产品" min-width="145" />
                <VxeColumn field="material" title="材质" min-width="90" />
                <VxeColumn field="specification" title="规格" min-width="130" />
                <VxeColumn field="drawing" title="图号" min-width="110" />
                <VxeColumn title="需求量" width="105">
                    <template #default="{ row }">{{ row.quantity }} {{ row.unit }}</template>
                </VxeColumn>
                <VxeColumn title="需求日期" width="125">
                    <template #default="{ row }">{{ row.requiredDeliveryDate?.slice(0, 10) || '—' }}</template>
                </VxeColumn>
                <VxeColumn v-if="!supplier" title="受邀厂商" min-width="170">
                    <template #default="{ row }">
                        {{ row.invitations.map((invite: { supplierName: string }) => invite.supplierName).join('、') }}
                    </template>
                </VxeColumn>
                <VxeColumn v-if="supplier" title="状态" width="105">
                    <template #default="{ row }">
                        {{
                            detail.voidedAt
                                ? '已作废'
                                : row.award?.acceptedAt
                                  ? '已接单'
                                  : row.award
                                    ? '已中标'
                                    : row.awarded
                                      ? '已定标'
                                      : row.invitations[0]?.declinedAt
                                        ? '不参与'
                                        : row.invitations[0]?.quote?.isWithdrawn
                                          ? '已撤回'
                                          : row.invitations[0]?.quote
                                            ? '已报价'
                                            : status(detail) === '询价中'
                                              ? '待报价'
                                              : '已截止'
                        }}
                    </template>
                </VxeColumn>
                <VxeColumn title="操作" :min-width="supplier ? 215 : 105">
                    <template #default="{ row }">
                        <el-button
                            v-if="!supplier"
                            link
                            type="primary"
                            @click="
                                router.push({
                                    name: row.awarded ? 'award-archive' : 'compare-offers',
                                    query: { inquiry: detail?.id, line: row.id },
                                })
                            ">
                            {{ row.awarded ? '查看定标' : '比价' }}
                        </el-button>
                        <template v-else-if="canChange(row)">
                            <el-button link type="primary" :disabled="acting" @click="editing = row">
                                {{ row.invitations[0]?.quote ? '更新报价' : '提交报价' }}
                            </el-button>
                            <el-button
                                v-if="row.invitations[0]?.quote && !row.invitations[0].quote.isWithdrawn"
                                link
                                type="danger"
                                :disabled="acting"
                                @click="
                                    runAction('确认撤回当前报价？', () =>
                                        supplierQuotes.withdraw(row.id, row.invitations[0].quote.version)
                                    )
                                ">
                                撤回
                            </el-button>
                            <el-button
                                v-else
                                link
                                :disabled="acting"
                                @click="
                                    runAction('确认本厂不参与这条询价明细？', () => supplierQuotes.decline(row.id))
                                ">
                                不参与
                            </el-button>
                        </template>
                        <el-button
                            v-else-if="supplier && state.supplierAccess?.canQuote && row.award && !row.award.acceptedAt"
                            link
                            type="primary"
                            :disabled="acting"
                            @click="runAction('确认本厂接受此定标？', () => supplierQuotes.confirmAward(row.award.id))">
                            确认接单
                        </el-button>
                    </template>
                </VxeColumn>
            </VxeTable>
        </template>
    </ProcurementPanel>
</template>
<style scoped>
.pager {
    justify-content: flex-end;
    margin-top: 14px;
}
.inquiry-title {
    font-size: 17px;
    margin: 0 0 14px;
}
.inquiry-lines {
    margin-top: 16px;
}
</style>
