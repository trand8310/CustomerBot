<script setup lang="ts">
import { computed, onActivated, reactive, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import dayjs from 'dayjs';
import { getProducts, getSuppliers } from '../../api/catalog';
import type { Product, Supplier } from '../../api/procurement';
import { purchaseInquiries, type Attachment, type InquiryDraft } from '../../api/procurement-workflow';
import { encodeProcurementFiles, selectProcurementFiles } from '../../composables/procurement-files';
import ProcurementPanel from '../../components/procurement-panel/procurement-panel.vue';
const router = useRouter();
const route = useRoute();
const isEdit = route.name === 'edit-inquiry';
const editId = computed(() =>
    isEdit && route.name === 'edit-inquiry' ? Number(route.query.id) || undefined : undefined
);
const editVersion = ref<string>();
const editLoading = ref(false);
const editError = ref('');
const retainedFiles = ref<Attachment[]>([]);
let editRequest = 0;

async function loadEdit() {
    const id = editId.value;
    const request = ++editRequest;
    editVersion.value = undefined;
    editError.value = '';
    if (!id) {
        editLoading.value = false;
        if (isEdit) editError.value = '请选择要修改的询价。';
        return;
    }
    editLoading.value = true;
    try {
        const inquiry = await purchaseInquiries.get(id);
        if (request !== editRequest) return;
        if (!inquiry.canEdit || !inquiry.version) {
            editError.value = '当前询价已截止或已有厂商响应，无法修改。';
            return;
        }
        Object.assign(draft, {
            title: inquiry.title,
            closesAt: dayjs(inquiry.closesAt).format('YYYY-MM-DDTHH:mm:ss'),
            sealedBids: inquiry.sealedBids,
            requiresInvoice: inquiry.requiresInvoice,
            deliveryAddress: inquiry.deliveryAddress ?? '',
            notes: inquiry.notes ?? '',
            supplierIds: [],
            lines: inquiry.lines.map((line) => ({
                key: ++nextLineKey,
                productId: String(line.productId),
                quantity: line.quantity,
                delivery: line.requiredDeliveryDate?.slice(0, 10) ?? '',
                supplierIds: line.invitations.map((invite) => String(invite.supplierId)),
            })),
        });
        retainedFiles.value = inquiry.attachments;
        files.value = [];
        editVersion.value = inquiry.version;
    } catch {
        if (request === editRequest) editError.value = '询价加载失败。';
    } finally {
        if (request === editRequest) editLoading.value = false;
    }
}
const saving = ref(false);
const files = ref<File[]>([]);
let nextLineKey = 0;
const newLine = () => ({
    key: ++nextLineKey,
    productId: '',
    quantity: 1,
    delivery: '',
    supplierIds: [] as string[],
});
const blank = () => ({
    title: '',
    closesAt: '',
    sealedBids: false,
    requiresInvoice: false,
    deliveryAddress: '',
    notes: '',
    supplierIds: [] as string[],
    lines: [newLine()],
});
const draft = reactive(blank());
const products = ref<Product[]>([]);
const suppliers = ref<Supplier[]>([]);
const loading = ref(false);
const loadFailed = ref(false);
function chooseFiles(event: Event) {
    files.value = selectProcurementFiles(event);
    (event.target as HTMLInputElement).value = '';
}
async function loadCatalogs() {
    if (loading.value) return;
    loading.value = true;
    try {
        [products.value, suppliers.value] = await Promise.all([getProducts(), getSuppliers()]);
        loadFailed.value = false;
    } catch {
        loadFailed.value = true;
    } finally {
        loading.value = false;
    }
}
onActivated(loadCatalogs);
watch(
    editId,
    () => {
        if (isEdit && route.name === 'edit-inquiry') void loadEdit();
        else ++editRequest;
    },
    { immediate: true }
);
async function submit() {
    if (loading.value || loadFailed.value || saving.value || (isEdit && !editVersion.value)) return;
    if (
        !draft.title.trim() ||
        !draft.closesAt ||
        !dayjs(draft.closesAt).isAfter(dayjs()) ||
        !draft.lines.length ||
        draft.lines.some(
            (line) =>
                !products.value.some((product) => product.id === line.productId) ||
                !(line.quantity > 0) ||
                !(line.supplierIds.length || draft.supplierIds.length)
        )
    ) {
        ElMessage.warning('请核对询价主题、截止时间、产品数量，并为每条明细指定厂商。');
        return;
    }
    if (files.value.length + retainedFiles.value.length > 3) {
        ElMessage.warning('询价最多保留 3 个附件。');
        return;
    }
    saving.value = true;
    try {
        const draftInput: InquiryDraft = {
            title: draft.title.trim(),
            closesAt: dayjs(draft.closesAt).toISOString(),
            sealedBids: draft.sealedBids,
            requiresInvoice: draft.requiresInvoice,
            deliveryAddress: draft.deliveryAddress.trim(),
            notes: draft.notes.trim(),
            supplierIds: draft.supplierIds.map(Number),
            lines: draft.lines.map((line) => ({
                productId: Number(line.productId),
                quantity: line.quantity,
                requiredDeliveryDate: line.delivery || undefined,
                supplierIds: line.supplierIds.length ? line.supplierIds.map(Number) : undefined,
            })),
            attachments: await encodeProcurementFiles(files.value).catch((error) => {
                ElMessage.error(error.message);
                throw error;
            }),
        };
        const inquiry =
            isEdit && editId.value && editVersion.value
                ? await purchaseInquiries.update({
                      ...draftInput,
                      id: editId.value,
                      version: editVersion.value,
                      retainAttachmentIds: retainedFiles.value.map((file) => file.id),
                  })
                : await purchaseInquiries.create(draftInput);
        Object.assign(draft, blank());
        files.value = [];
        retainedFiles.value = [];
        ElMessage.success(isEdit ? '询价已更新' : '询价已发布');
        await router.push({ name: 'purchase-inquiries', query: { id: inquiry.id } });
    } catch {
        // The API client reports request errors and form entries are retained.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <ProcurementPanel v-loading="editLoading" class="issue-panel">
        <template #heading>
            <div class="page-heading">
                <span class="page-icon"><i class="fa-solid fa-file-circle-plus" aria-hidden="true"></i></span>
                <div>
                    <h1>{{ isEdit ? '修改询价' : '发起询价' }}</h1>
                    <p>填写采购需求并指定受邀厂商，发布后由厂商在线报价。</p>
                </div>
            </div>
        </template>
        <template #actions>
            <el-button @click="router.push({ name: 'purchase-inquiries', query: isEdit ? { id: editId } : {} })">
                <i class="fa-solid fa-arrow-left" aria-hidden="true"></i>
                {{ isEdit ? '返回询价' : '返回列表' }}
            </el-button>
            <el-button v-if="isEdit && editError" @click="loadEdit">重新加载</el-button>
            <el-button v-if="loadFailed" :loading="loading" @click="loadCatalogs">重试加载档案</el-button>
        </template>
        <el-alert
            v-if="!loading && !loadFailed && (!products.length || !suppliers.length)"
            type="info"
            :closable="false"
            title="请先在产品列表和厂商列表中添加询价所需的产品和厂商。" />
        <el-alert v-if="isEdit && editError" :title="editError" type="warning" :closable="false" />
        <form
            v-if="!isEdit || editVersion"
            v-loading="loading"
            class="business-form"
            novalidate
            @submit.prevent="submit">
            <section class="form-section">
                <div class="section-heading">
                    <span class="section-number">01</span>
                    <div>
                        <h2>询价信息</h2>
                        <p>确定报价规则、交付要求与默认邀请范围</p>
                    </div>
                </div>
                <div class="fields">
                    <div class="field span-5">
                        <span class="field-caption required">询价主题</span>
                        <el-input v-model="draft.title" maxlength="200" placeholder="输入采购项目或用途" />
                    </div>
                    <div class="field span-3">
                        <span class="field-caption required">报价截止时间</span>
                        <el-date-picker
                            v-model="draft.closesAt"
                            type="datetime"
                            value-format="YYYY-MM-DDTHH:mm:ss"
                            placeholder="选择截止时间" />
                    </div>
                    <div class="field span-4">
                        <span class="field-caption">默认邀请厂商</span>
                        <el-select
                            v-model="draft.supplierIds"
                            multiple
                            filterable
                            collapse-tags
                            collapse-tags-tooltip
                            placeholder="选择厂商，可在明细中单独指定">
                            <el-option v-for="s in suppliers" :key="s.id" :label="s.name" :value="s.id" />
                        </el-select>
                    </div>
                    <div class="field span-3">
                        <span class="field-caption">报价方式</span>
                        <el-select v-model="draft.sealedBids">
                            <el-option :value="false" label="明标" />
                            <el-option :value="true" label="暗标（截止后查看报价）" />
                        </el-select>
                    </div>
                    <div class="field span-5">
                        <span class="field-caption">送货地址</span>
                        <el-input
                            v-model="draft.deliveryAddress"
                            maxlength="256"
                            placeholder="填写收货地点或工厂地址" />
                    </div>
                    <div class="field span-4 invoice-field">
                        <span class="field-caption">发票要求</span>
                        <el-checkbox v-model="draft.requiresInvoice">要求厂商提供发票</el-checkbox>
                    </div>
                    <div class="field span-7">
                        <span class="field-caption">询价说明</span>
                        <el-input
                            v-model="draft.notes"
                            type="textarea"
                            :rows="3"
                            maxlength="2000"
                            placeholder="补充技术、包装或交付要求" />
                    </div>
                    <div class="field span-5">
                        <span class="field-caption">图纸与技术附件</span>
                        <label class="upload-zone">
                            <input type="file" multiple @change="chooseFiles" />
                            <i class="fa-solid fa-cloud-arrow-up" aria-hidden="true"></i>
                            <span>
                                <strong>选择文件</strong>
                                <small>最多 3 个，每个不超过 1 MB</small>
                            </span>
                        </label>
                        <div v-if="retainedFiles.length || files.length" class="file-list">
                            <div v-for="file in retainedFiles" :key="file.id" class="file-item">
                                <i class="fa-regular fa-file-lines" aria-hidden="true"></i>
                                <span>{{ file.fileName }}</span>
                                <button
                                    type="button"
                                    title="移除附件"
                                    @click="retainedFiles = retainedFiles.filter((item) => item.id !== file.id)">
                                    ×
                                </button>
                            </div>
                            <div v-for="(file, index) in files" :key="file.name + index" class="file-item">
                                <i class="fa-regular fa-file-lines" aria-hidden="true"></i>
                                <span>{{ file.name }}</span>
                                <button type="button" title="移除附件" @click="files.splice(index, 1)">×</button>
                            </div>
                        </div>
                    </div>
                </div>
            </section>
            <section class="form-section details-section">
                <div class="section-heading">
                    <span class="section-number">02</span>
                    <div>
                        <h2>询价明细</h2>
                        <p>逐项填写数量与交期，可为每项指定不同的报价厂商</p>
                    </div>
                    <span class="line-count">{{ draft.lines.length }} 项产品</span>
                </div>
                <div v-for="(line, index) in draft.lines" :key="line.key" class="line-entry">
                    <div class="line-heading">
                        <strong>明细 {{ String(index + 1).padStart(2, '0') }}</strong>
                        <el-button
                            text
                            type="danger"
                            :disabled="draft.lines.length === 1"
                            @click="draft.lines.splice(index, 1)">
                            移除
                        </el-button>
                    </div>
                    <div class="line-fields">
                        <div class="field line-product">
                            <span class="field-caption required">产品规格</span>
                            <el-select v-model="line.productId" filterable placeholder="选择产品">
                                <el-option
                                    v-for="p in products"
                                    :key="p.id"
                                    :value="p.id"
                                    :label="[p.name, p.material, p.specification].join(' · ')" />
                            </el-select>
                        </div>
                        <div class="field line-quantity">
                            <span class="field-caption required">需求数量</span>
                            <div class="quantity-control">
                                <el-input-number
                                    v-model="line.quantity"
                                    aria-label="数量"
                                    :min="0.0001"
                                    :precision="4"
                                    :controls="false" />
                                <span>{{ products.find((p) => p.id === line.productId)?.unit || '单位' }}</span>
                            </div>
                        </div>
                        <div class="field">
                            <span class="field-caption">需求日期</span>
                            <el-date-picker
                                v-model="line.delivery"
                                type="date"
                                value-format="YYYY-MM-DD"
                                placeholder="选择日期" />
                        </div>
                        <div class="field">
                            <span class="field-caption">本明细邀请厂商</span>
                            <el-select
                                v-model="line.supplierIds"
                                multiple
                                filterable
                                collapse-tags
                                collapse-tags-tooltip
                                placeholder="留空则沿用默认厂商">
                                <el-option v-for="s in suppliers" :key="s.id" :label="s.name" :value="s.id" />
                            </el-select>
                        </div>
                    </div>
                </div>
                <el-button class="add-line" plain @click="draft.lines.push(newLine())">
                    <i class="fa-solid fa-plus" aria-hidden="true"></i>
                    添加明细
                </el-button>
            </section>
            <div class="form-actions">
                <span>发布后，受邀厂商将在报价管理中查看询价。</span>
                <el-button @click="router.push({ name: 'purchase-inquiries', query: isEdit ? { id: editId } : {} })">
                    取消
                </el-button>
                <el-button
                    type="primary"
                    native-type="submit"
                    :loading="saving"
                    :disabled="loading || loadFailed || !products.length || !suppliers.length">
                    {{ isEdit ? '保存修改' : '发起询价' }}
                </el-button>
            </div>
        </form>
    </ProcurementPanel>
</template>
<style scoped>
.issue-panel :deep(.card-heading) {
    min-height: 70px;
    padding: 12px 24px;
    background: #fff;
}
.issue-panel :deep(.actions .el-button) {
    border-radius: 7px;
}
.issue-panel :deep(.procurement-body) {
    padding: 0 24px 24px;
}
.issue-panel :deep(.business-form) {
    max-width: 1680px;
    padding: 0;
}
.page-heading {
    display: flex;
    align-items: center;
    gap: 14px;
}
.page-heading h1 {
    margin: 0;
    color: var(--app-text);
    font-size: 18px;
    font-weight: 650;
    line-height: 1.4;
}
.page-heading p {
    margin: 3px 0 0;
    color: var(--app-muted);
    font-size: 12px;
}
.page-icon {
    display: grid;
    width: 38px;
    height: 38px;
    place-items: center;
    border-radius: 10px;
    background: #e8f0fd;
    color: var(--app-accent);
    font-size: 16px;
}
.form-section {
    padding: 26px 0 28px;
    border-bottom: 1px solid var(--app-border);
}
.section-heading {
    display: flex;
    align-items: center;
    gap: 12px;
    margin-bottom: 22px;
}
.section-heading h2 {
    margin: 0;
    color: var(--app-text);
    font-size: 16px;
    font-weight: 650;
}
.section-heading p {
    margin: 3px 0 0;
    color: var(--app-muted);
    font-size: 12px;
}
.section-number {
    display: grid;
    width: 30px;
    height: 30px;
    flex: none;
    place-items: center;
    border-radius: 8px;
    background: #eaf1fd;
    color: #3262ad;
    font-size: 12px;
    font-weight: 700;
}
.line-count {
    margin-inline-start: auto;
    color: var(--app-muted);
    font-size: 12px;
}
.issue-panel :deep(.fields) {
    grid-template-columns: repeat(12, minmax(0, 1fr));
    gap: 20px 22px;
}
.span-3 {
    grid-column: span 3;
}
.span-4 {
    grid-column: span 4;
}
.span-5 {
    grid-column: span 5;
}
.span-7 {
    grid-column: span 7;
}
.issue-panel :deep(.business-form) {
    --el-component-size: 40px;
    --el-border-radius-base: 7px;
    --el-border-color: #cfd9e5;
    --el-border-color-hover: #9cacc1;
}
.issue-panel :deep(.business-form .field) {
    display: flex;
    align-items: stretch;
    justify-content: start;
    gap: 8px;
    font-weight: 500;
}
.issue-panel :deep(.business-form .field:has(> .field-caption)) {
    padding-top: 0;
}
.issue-panel :deep(.business-form .field-caption) {
    position: static;
    padding: 0;
    background: none;
    color: #35475d;
    font-size: 12px;
    font-weight: 600;
    line-height: 17px;
}
.required::after {
    content: ' *';
    color: #d35151;
}
.issue-panel :deep(.business-form :is(.el-input__wrapper, .el-select__wrapper)) {
    min-height: 40px;
    border-radius: 7px;
}
.issue-panel :deep(.business-form .el-input-number) {
    height: 40px;
    line-height: 38px;
}
.issue-panel :deep(.business-form .el-textarea__inner) {
    min-height: 88px !important;
    padding: 10px 12px;
    border-radius: 7px;
}
.invoice-field .el-checkbox {
    min-height: 40px;
    padding: 0 12px;
    border: 1px solid #d5deea;
    border-radius: 7px;
    margin: 0;
}
.upload-zone {
    display: flex;
    align-items: center;
    gap: 12px;
    min-height: 68px;
    padding: 10px 14px;
    border: 1px dashed #9bb6db;
    border-radius: 8px;
    background: #f7faff;
    color: #3062a6;
    cursor: pointer;
}
.upload-zone:hover {
    border-color: var(--app-accent);
    background: #eef5ff;
}
.upload-zone > i {
    font-size: 20px;
}
.upload-zone strong {
    display: block;
    font-size: 13px;
}
.upload-zone small {
    display: block;
    margin-top: 3px;
    color: var(--app-muted);
    font-size: 11px;
}
.upload-zone input {
    display: none;
}
.file-list {
    display: grid;
    gap: 4px;
}
.file-item {
    display: flex;
    align-items: center;
    gap: 8px;
    min-width: 0;
    padding: 4px 8px;
    border-radius: 5px;
    background: #f3f6fa;
    font-size: 12px;
}
.file-item span {
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.file-item button {
    border: 0;
    background: none;
    color: #77869a;
    cursor: pointer;
    font-size: 18px;
}
.file-item button:hover {
    color: #d35151;
}
.details-section {
    padding-bottom: 22px;
}
.line-entry {
    padding: 16px 18px;
    border: 1px solid #dce4ef;
    border-radius: 9px;
    background: #fbfcfe;
    margin-bottom: 10px;
}
.line-heading {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 16px;
}
.line-heading strong {
    color: #28466d;
    font-size: 13px;
}
.line-heading :deep(.el-button) {
    height: 24px;
    padding: 0 6px;
    font-size: 12px;
}
.line-fields {
    display: grid;
    grid-template-columns: minmax(0, 4fr) minmax(130px, 1.35fr) minmax(150px, 1.65fr) minmax(0, 3fr);
    gap: 18px;
}
.quantity-control {
    display: flex;
    align-items: center;
    min-width: 0;
}
.quantity-control :deep(.el-input-number) {
    flex: 1;
    min-width: 0;
}
.quantity-control :deep(.el-input__inner) {
    text-align: right;
}
.quantity-control > span {
    flex: none;
    margin-inline-start: 8px;
    color: var(--app-muted);
    font-size: 12px;
}
.issue-panel :deep(.business-form .add-line) {
    width: 100%;
    height: 42px;
    margin-top: 2px;
    border: 1px dashed #9eb4d1;
    border-radius: 7px;
    background: #f8fbff;
    color: #2b5d9d;
}
.add-line i {
    margin-inline-end: 8px;
}
.issue-panel :deep(.form-actions) {
    margin-top: 0;
    padding-top: 20px;
    border: 0;
    align-items: center;
}
.form-actions > span {
    margin-inline-end: auto;
    color: var(--app-muted);
    font-size: 12px;
}
.issue-panel :deep(.form-actions .el-button) {
    height: 38px;
    min-width: 96px;
    border-radius: 7px;
}
@media (max-width: 1200px) {
    .issue-panel :deep(.fields) {
        grid-template-columns: repeat(6, minmax(0, 1fr));
    }
    .span-3 {
        grid-column: span 3;
    }
    .span-4,
    .span-5,
    .span-7 {
        grid-column: span 6;
    }
    .line-fields {
        grid-template-columns: repeat(2, minmax(0, 1fr));
    }
    .line-product {
        grid-column: span 2;
    }
}
@media (max-width: 700px) {
    .issue-panel :deep(.card-heading) {
        align-items: flex-start;
    }
    .issue-panel :deep(.procurement-body) {
        padding: 0 16px 16px;
    }
    .issue-panel :deep(.fields) {
        grid-template-columns: 1fr;
    }
    .span-3,
    .span-4,
    .span-5,
    .span-7 {
        grid-column: auto;
    }
    .line-fields {
        grid-template-columns: 1fr;
    }
    .line-product {
        grid-column: auto;
    }
    .form-actions > span {
        display: none;
    }
    .page-heading p {
        max-width: 24ch;
    }
}
</style>
