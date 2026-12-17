<script setup lang="ts">
import { computed, onActivated, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { useMediaQuery } from '@vueuse/core';
import { ElMessage, ElMessageBox } from 'element-plus';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import dayjs from 'dayjs';
import { state, t } from '../../api';
import {
    purchaseInquiries,
    supplierQuotes,
    type Inquiry,
    type InquiryChange,
    type InquiryLine,
} from '../../api/procurement-workflow';
import { useProcurementPage } from '../../composables/procurement-page';
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
import ProcurementPanel from '../procurement-panel/procurement-panel.vue';
import ListWorkspace from '../list-workspace/list-workspace.vue';
import RowNumber from '../procurement-panel/row-number.vue';
import QuoteSheet from '../../views/record-offer/quote-sheet.vue';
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
const editing = ref<InquiryLine | 'sheet'>();
const editableLines = computed(() => detail.value?.lines.filter(canChange) ?? []);
const pendingLines = computed(() => detail.value?.lines.filter(line => line.award && !line.award.acceptedAt) ?? []);
const narrowScreen = useMediaQuery('(max-width: 700px)');
function clearSearch() {
    keyword.value = '';
    return search();
}
const acting = ref(false);
// Keep the quote editor mounted while another workspace tab owns the route.
const id = computed<number | undefined>((previous) => {
    if (route.name !== routeName) return previous;
    return Number(route.query.id) > 0 ? Number(route.query.id) : undefined;
});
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
    Title: 'InquirySubject',
    ClosesAt: 'QuoteDeadline',
    ClosedAt: 'ActualClosingTime',
    VoidedAt: 'VoidedAt',
    VoidReason: 'VoidReason',
    SealedBids: 'BiddingMethod',
    RequiresInvoice: 'InvoiceRequirement',
    DeliveryAddress: 'DeliveryAddress',
    Notes: 'InquiryNotes',
    Lines: 'InquiryLinesAndSuppliers',
    Attachments: 'InquiryAttachments',
};
const changeActionLabels: Record<string, string> = {
    '发起': 'InquiryActionCreated',
    '修改': 'InquiryActionUpdated',
    '删除': 'InquiryActionDeleted',
    '提前截止': 'InquiryActionClosedEarly',
    '作废': 'InquiryActionVoided',
};
function displayAction(action: string): string {
    const key = changeActionLabels[action];
    return key ? t(key) : action;
}
function snapshot(change?: InquiryChange): Record<string, unknown> {
    try {
        return change ? JSON.parse(change.snapshotJson) : {};
    } catch {
        return {};
    }
}
function displayField(key: string, value: unknown): string {
    if (value === undefined || value === null || value === '') return '—';
    if (key === 'SealedBids') return t(value ? 'SealedBid' : 'OpenBid');
    if (key === 'RequiresInvoice') return t(value ? 'InvoiceRequired' : 'NoInvoiceRequired');
    if (key.endsWith('At')) return dayjs(String(value)).format('YYYY-MM-DD HH:mm');
    if (key === 'Attachments') return (value as string[]).join(t('ListSeparator')) || '—';
    if (key === 'Lines')
        return (
            (value as { ProductName: string; Quantity: number; Unit: string; Suppliers: string[] }[])
                .map((line) =>
                    t('InquirySnapshotLine', undefined, line.ProductName, line.Quantity, line.Unit, line.Suppliers.join(t('ListSeparator')))
                )
                .join(t('SnapshotLineSeparator')) || '—'
        );
    return String(value);
}
function changeRows(index: number) {
    const now = snapshot(changes.value[index]);
    const before = snapshot(changes.value[index + 1]);
    return Object.keys(fieldLabels)
        .filter((key) => JSON.stringify(now[key]) !== JSON.stringify(before[key]))
        .map((key) => ({
            label: t(fieldLabels[key]),
            before: displayField(key, before[key]),
            after: displayField(key, now[key]),
        }));
}
watch(id, (current, previous) => {
    void loadDetail();
    if (props.supplier && previous && !current && route.name === routeName) void load();
});
onActivated(() => {
    if (!detailLoading.value && (!editing.value || !state.supplierAccess?.canQuote)) void loadDetail();
});

function view(id?: number) {
    return router.push({ name: routeName, query: id ? { id } : {} });
}
function status(inquiry: Inquiry) {
    if (inquiry.voidedAt) return 'Voided';
    if (inquiry.closedAt || !dayjs(inquiry.closesAt).isAfter(dayjs())) return 'Closed';
    return 'InquiryOpen';
}

async function voidInquiry(inquiry: Inquiry) {
    if (acting.value) return;
    acting.value = true;
    try {
        const { value } = await ElMessageBox.prompt(t('VoidInquiryWarning'), t('VoidInquiry'), {
            inputPlaceholder: t('EnterVoidReason'),
            inputValidator: (value) => (!!value?.trim() && value.length <= 1000) || t('VoidReasonValidation'),
            confirmButtonText: t('ConfirmVoid'),
            cancelButtonText: t('Cancel'),
            type: 'warning',
        });
        await purchaseInquiries.void(inquiry.id, value.trim());
        ElMessage.success(t('InquiryVoided'));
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
        status(detail.value) === 'InquiryOpen' &&
        !line.awarded &&
        !line.invitations[0]?.declinedAt &&
        dayjs(detail.value?.closesAt).isAfter(dayjs())
    );
}
function acceptAward(line: InquiryLine) {
    const award = line.award;
    if (!award || award.acceptedAt || !state.supplierAccess?.canQuote) return;
    return runAction(t('ConfirmAcceptAward', undefined, line.productName), () => supplierQuotes.confirmAward(award.id));
}
async function runAction(message: string, action: () => Promise<unknown>) {
    if (acting.value) return;
    acting.value = true;
    try {
        await ElMessageBox.confirm(message, t('ConfirmAction'), { type: 'warning', confirmButtonText: t('OK'), cancelButtonText: t('Cancel') });
        await action();
        ElMessage.success(t('OperationSuccessful'));
        await loadDetail();
    } catch {
        // Cancellation is silent. The API client reports request errors.
    } finally {
        acting.value = false;
    }
}
</script>
<template>
    <component
        :is="supplier ? ListWorkspace : ProcurementPanel"
        v-if="!id"
        v-bind="supplier ? { title: t('SupplierInvitedInquiries'), busy: loading, hideCreate: true } : {}"
        v-on="supplier ? { search, refresh: load, clear: clearSearch } : {}">
        <template v-if="supplier" #filters>
            <el-input
                v-model="keyword"
                clearable
                :aria-label="t('SearchInquiryNumberOrSubject')"
                :placeholder="t('SearchInquiryNumberOrSubject')"
                @clear="search" />
        </template>
        <template v-else #actions>
            <el-input
                v-model="keyword"
                clearable
                :placeholder="t('SearchInquiryNumberOrSubject')"
                style="width: 210px"
                @keyup.enter="search"
                @clear="search" />
            <el-button :loading="loading" @click="search">{{ t('Search') }}</el-button>
            <el-button @click="load">{{ t('Refresh') }}</el-button>
            <el-button type="primary" @click="router.push({ name: 'issue-inquiry' })">{{ t('IssueInquiry') }}</el-button>
        </template>
        <el-alert v-if="!available" :title="t('SupplierNotLinked')" :closable="false" type="info" />
        <VxeTable
            v-else
            v-loading="loading"
            border
            size="small"
            :data="rows"
            :seq-config="supplier ? { startIndex: (page - 1) * pageSize } : undefined"
            :row-config="supplier ? { keyField: 'id', isHover: true } : undefined"
            :empty-text="failed ? t('InquiryListLoadFailed') : t('NoInquiries')">
            <RowNumber />
            <VxeColumn field="number" :title="t('InquiryNumberAndVersion')" min-width="250" show-overflow>
                <template #default="{ row }">{{ row.number }} · V{{ row.revision }}</template>
            </VxeColumn>
            <VxeColumn field="title" :title="t('InquirySubject')" min-width="180" show-overflow />
            <VxeColumn :title="t('BiddingMethod')" width="95">
                <template #default="{ row }">{{ t(row.sealedBids ? 'SealedBid' : 'OpenBid') }}</template>
            </VxeColumn>
            <VxeColumn :title="t('InquiryIssuedAt')" width="165">
                <template #default="{ row }">{{ dayjs(row.issuedAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn :title="t('QuoteDeadline')" width="165">
                <template #default="{ row }">{{ dayjs(row.closesAt).format('YYYY-MM-DD HH:mm') }}</template>
            </VxeColumn>
            <VxeColumn v-if="supplier" :title="t('MySupplierQuotes')" width="155">
                <template #default="{ row }">
                    <span v-if="row.quotedLineCount == null || !row.invitedLineCount">—</span>
                    <el-tag v-else-if="row.quotedLineCount === 0" size="small" type="info">{{ t('NotQuoted') }}</el-tag>
                    <el-tag v-else-if="row.quotedLineCount === row.invitedLineCount" size="small" type="success">
                        {{ t('Quoted') }}
                    </el-tag>
                    <el-tag v-else size="small" type="warning">
                        {{ t('PartiallyQuoted', undefined, row.quotedLineCount, row.invitedLineCount) }}
                    </el-tag>
                </template>
            </VxeColumn>
            <VxeColumn :title="t('Status')" width="100">
                <template #default="{ row }">
                    <el-tag
                        size="small"
                        :type="status(row) === 'Voided' ? 'danger' : status(row) === 'Closed' ? 'info' : 'success'">
                        {{ t(status(row)) }}
                    </el-tag>
                </template>
            </VxeColumn>
            <VxeColumn :title="t('Actions')" :width="supplier ? 145 : 110">
                <template #default="{ row }">
                    <el-button link type="primary" @click="view(row.id)">
                        {{ supplier && row.pendingAcceptanceCount ? t('PendingAcceptanceCount', undefined, row.pendingAcceptanceCount) : t('Details') }}
                    </el-button>
                </template>
            </VxeColumn>
        </VxeTable>
        <template #pager>
            <el-pagination
                v-if="total"
                :class="{ pager: !supplier }"
                v-model:current-page="page"
                :page-size="pageSize"
                :total="total"
                layout="total, prev, pager, next"
                @current-change="load" />
        </template>
    </component>
    <ProcurementPanel v-else v-loading="detailLoading" :class="{ 'inquiry-form-panel': supplier }">
        <template v-if="supplier" #heading>
            <div class="page-heading">
                <span class="page-icon"><i class="fa-solid fa-envelope-open-text" aria-hidden="true"></i></span>
                <div>
                    <h1>
                        {{ editing === 'sheet' ? t('MultiProductQuote') : editing ? t('FillQuote') : detail?.title || t('InquiryDetails') }}
                    </h1>
                    <p v-if="editing && detail">{{ detail.number }} · V{{ detail.revision }} · {{ detail.title }}</p>
                </div>
            </div>
        </template>
        <template #actions>
            <el-button v-if="editing" @click="editing = undefined">{{ t('BackToDetails') }}</el-button>
            <el-button v-else @click="view()">{{ t('BackToList') }}</el-button>
            <el-button v-if="!editing" @click="loadDetail">{{ t('Refresh') }}</el-button>
            <el-button
                v-if="supplier && !editing && editableLines.length > 1"
                type="primary"
                @click="editing = 'sheet'">
                {{ t('MultiProductQuote') }}
            </el-button>
            <template v-if="!supplier && detail">
                <el-button
                    v-if="detail.canEdit"
                    :disabled="acting"
                    @click="router.push({ name: 'edit-inquiry', query: { id: detail.id } })">
                    {{ t('Edit') }}
                </el-button>
                <el-button
                    v-if="detail.canDelete"
                    :disabled="acting"
                    @click="
                        runAction(t('ConfirmDeleteUnansweredInquiry'), async () => {
                            await purchaseInquiries.delete(detail!.id);
                            await view();
                            await load();
                        })
                    ">
                    {{ t('Delete') }}
                </el-button>
                <el-button
                    v-if="detail.canClose"
                    type="warning"
                    plain
                    :disabled="acting"
                    @click="
                        runAction(t('ConfirmCloseInquiryEarly'), () =>
                            purchaseInquiries.close(detail!.id)
                        )
                    ">
                    {{ t('CloseInquiryEarly') }}
                </el-button>
                <el-button v-if="detail.canVoid" type="danger" plain :disabled="acting" @click="voidInquiry(detail)">
                    {{ t('VoidInquiry') }}
                </el-button>
            </template>
        </template>
        <el-alert v-if="detailFailed" :title="t('InquiryDetailsLoadFailed')" :closable="false" type="error" />
        <QuoteSheet
            v-if="editing === 'sheet' && detail"
            :lines="editableLines"
            :inquiry="detail"
            @submitted="loadDetail" />
        <RecordOffer
            v-else-if="editing && editing !== 'sheet' && detail"
            :key="editing.id"
            :line="editing"
            :inquiry="detail"
            @submitted="loadDetail" />
        <template v-else-if="detail">
            <h2 v-if="!supplier" class="inquiry-title">{{ detail.title }}</h2>
            <section v-if="supplier && pendingLines.length" class="pending-awards">
                <h2>{{ t('PendingAcceptanceCount', undefined, pendingLines.length) }}</h2>
                <p v-if="!state.supplierAccess?.canQuote">{{ t('AcceptancePermissionRequired') }}</p>
                <div v-for="item in pendingLines" :key="item.id" class="pending-award">
                    <span><strong>{{ item.productName }}</strong> · {{ item.specification }} · {{ item.quantity }} {{ item.unit }}</span>
                    <el-button v-if="state.supplierAccess?.canQuote" type="primary" size="small" :disabled="acting"
                        @click="acceptAward(item)">{{ t('ConfirmOrder') }}</el-button>
                </div>
            </section>
            <el-descriptions :column="supplier && narrowScreen ? 1 : 2" border>
                <el-descriptions-item :label="t('InquiryNumber')">
                    {{ detail.number }} · V{{ detail.revision }}
                </el-descriptions-item>
                <el-descriptions-item :label="t('QuoteDeadline')">
                    {{ dayjs(detail.closesAt).format('YYYY-MM-DD HH:mm') }}
                </el-descriptions-item>
                <el-descriptions-item :label="t('Status')">{{ t(status(detail)) }}</el-descriptions-item>
                <el-descriptions-item v-if="detail.closedAt" :label="t('ActualClosingTime')">
                    {{ dayjs(detail.closedAt).format('YYYY-MM-DD HH:mm') }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.voidReason" :label="t('VoidReason')">
                    {{ detail.voidReason }}
                </el-descriptions-item>
                <el-descriptions-item :label="t('BiddingMethod')">{{ t(detail.sealedBids ? 'SealedBid' : 'OpenBid') }}</el-descriptions-item>
                <el-descriptions-item :label="t('InvoiceRequirement')">
                    {{ t(detail.requiresInvoice ? 'InvoiceRequired' : 'NoInvoiceRequired') }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.deliveryAddress" :label="t('DeliveryAddress')">
                    {{ detail.deliveryAddress }}
                </el-descriptions-item>
                <el-descriptions-item v-if="detail.notes" :label="t('InquiryNotes')">{{ detail.notes }}</el-descriptions-item>
                <el-descriptions-item v-if="detail.attachments.length" :label="t('InquiryAttachments')">
                    <ProcurementAttachment
                        v-for="file in detail.attachments"
                        :key="file.id"
                        :file="file"
                        :supplier="supplier" />
                </el-descriptions-item>
            </el-descriptions>
            <el-collapse v-if="!supplier && changes.length" class="inquiry-changes">
                <el-collapse-item :title="t('ChangeHistory')" name="history">
                    <el-timeline>
                        <el-timeline-item
                            v-for="(change, index) in changes"
                            :key="change.id"
                            :timestamp="dayjs(change.at).format('YYYY-MM-DD HH:mm:ss')">
                            <strong>{{ change.actorName }} · {{ displayAction(change.action) }}</strong>
                            <el-table :data="changeRows(index)" size="small" border class="change-table">
                                <el-table-column prop="label" :label="t('ChangeContent')" width="145" />
                                <el-table-column prop="before" :label="t('PreviousVersion')" min-width="200" />
                                <el-table-column prop="after" :label="t('CurrentVersion')" min-width="200" />
                            </el-table>
                        </el-timeline-item>
                    </el-timeline>
                </el-collapse-item>
            </el-collapse>
            <h2 v-if="supplier" class="lines-heading">{{ t('ProductDetails') }}</h2>
            <VxeTable class="inquiry-lines" border size="small" :data="detail.lines">
                <RowNumber />
                <VxeColumn field="productName" :title="t('Product')" min-width="145" />
                <VxeColumn field="material" :title="t('Material')" min-width="90" />
                <VxeColumn field="specification" :title="t('Specification')" min-width="130" />
                <VxeColumn field="drawing" :title="t('DrawingNumber')" min-width="110" />
                <VxeColumn :title="t('RequiredQuantity')" width="105">
                    <template #default="{ row }">{{ row.quantity }} {{ row.unit }}</template>
                </VxeColumn>
                <VxeColumn :title="t('RequiredDeliveryDate')" width="125">
                    <template #default="{ row }">{{ row.requiredDeliveryDate?.slice(0, 10) || '—' }}</template>
                </VxeColumn>
                <VxeColumn v-if="!supplier" :title="t('InvitedSuppliers')" min-width="170">
                    <template #default="{ row }">
                        {{ row.invitations.map((invite: { supplierName: string }) => invite.supplierName).join('、') }}
                    </template>
                </VxeColumn>
                <VxeColumn v-if="supplier" :title="t('Status')" width="105">
                    <template #default="{ row }">
                        {{
                            t(detail.voidedAt
                                ? 'Voided'
                                : row.award?.acceptedAt
                                  ? 'Accepted'
                                  : row.award
                                    ? 'WonPendingAcceptance'
                                    : row.awarded
                                      ? 'Awarded'
                                      : row.invitations[0]?.declinedAt
                                        ? 'NotParticipating'
                                        : row.invitations[0]?.quote?.isWithdrawn
                                          ? 'Withdrawn'
                                          : row.invitations[0]?.quote
                                            ? 'Quoted'
                                            : status(detail) === 'InquiryOpen'
                                              ? 'WaitingForQuote'
                                              : 'Closed')
                        }}
                    </template>
                </VxeColumn>
                <VxeColumn :title="t('Actions')" :min-width="supplier ? 215 : 105">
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
                            {{ t(row.awarded ? 'ViewAward' : 'CompareByItemAction') }}
                        </el-button>
                        <template v-else-if="canChange(row)">
                            <el-button link type="primary" :disabled="acting" @click="editing = row">
                                {{ t(row.invitations[0]?.quote ? 'UpdateQuote' : 'SubmitQuote') }}
                            </el-button>
                            <el-button
                                v-if="row.invitations[0]?.quote && !row.invitations[0].quote.isWithdrawn"
                                link
                                type="danger"
                                :disabled="acting"
                                @click="
                                    runAction(t('ConfirmWithdrawQuote'), () =>
                                        supplierQuotes.withdraw(row.id, row.invitations[0].quote.version)
                                    )
                                ">
                                {{ t('WithdrawQuote') }}
                            </el-button>
                            <el-button
                                v-else
                                link
                                :disabled="acting"
                                @click="
                                    runAction(t('ConfirmDeclineInquiryLine'), () => supplierQuotes.decline(row.id))
                                ">
                                {{ t('NotParticipating') }}
                            </el-button>
                        </template>
                        <el-button
                            v-else-if="supplier && state.supplierAccess?.canQuote && row.award && !row.award.acceptedAt"
                            link
                            type="primary"
                            :disabled="acting"
                            @click="acceptAward(row)">
                            {{ t('ConfirmOrder') }}
                        </el-button>
                    </template>
                </VxeColumn>
            </VxeTable>
        </template>
    </ProcurementPanel>
</template>
<style scoped src="../procurement-panel/inquiry-form.css"></style>
<style scoped>
.pending-awards { margin-bottom: 16px; padding: 14px 18px; border: 1px solid var(--el-color-primary-light-7); border-radius: 8px; }
.pending-awards h2 { margin: 0 0 8px; font-size: 16px; }
.pending-award { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 8px; padding: 8px 0; }
.pending-award + .pending-award { border-top: 1px solid var(--app-border); }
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
.lines-heading {
    margin: 24px 0 0;
    font-size: 16px;
    font-weight: 650;
}
.inquiry-form-panel .page-heading {
    min-width: 0;
    overflow-wrap: anywhere;
}
.inquiry-form-panel :deep(.el-descriptions__table) {
    overflow-wrap: anywhere;
}
</style>
