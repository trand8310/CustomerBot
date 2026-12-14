<script setup lang="ts">
import ProcurementAttachment from '../../components/procurement-panel/procurement-attachment.vue';
import { computed, onActivated, reactive, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { t } from '../../api';
import dayjs from 'dayjs';
import { getProducts, getSuppliers } from '../../api/catalog';
import type { Product, Supplier } from '../../api/procurement';
import { purchaseInquiries, type Attachment, type InquiryDraft } from '../../api/procurement-workflow';
import { encodeProcurementFiles, selectProcurementFiles } from '../../composables/procurement-files';
import { useBusinessPreferencesStore } from '../../store/business-preferences';
import ProcurementPanel from '../../components/procurement-panel/procurement-panel.vue';
const router = useRouter();
const route = useRoute();
const business = useBusinessPreferencesStore();
const isEdit = route.name === 'edit-inquiry';
const editVersion = ref<string>();
const editId = computed<number | undefined>((previous) => {
    if (isEdit && route.name === 'edit-inquiry') return Number(route.query.id) || undefined;
    // Keep a loaded draft in its workspace tab until the user cancels or saves.
    return editVersion.value ? previous : undefined;
});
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
        if (isEdit) editError.value = 'SelectInquiryToEdit';
        return;
    }
    editLoading.value = true;
    try {
        const inquiry = await purchaseInquiries.get(id);
        if (request !== editRequest) return;
        if (!inquiry.canEdit || !inquiry.version) {
            editError.value = 'InquiryCannotEdit';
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
        if (request === editRequest) editError.value = 'InquiryLoadFailed';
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
function blank() {
    const defaults = isEdit ? undefined : business.defaults;
    return {
        title: '',
        closesAt: defaults?.deadlineDays ? dayjs().add(defaults.deadlineDays, 'day').format('YYYY-MM-DDTHH:mm:ss') : '',
        sealedBids: defaults?.sealedBids ?? false,
        requiresInvoice: defaults?.requiresInvoice ?? false,
        deliveryAddress: defaults?.deliveryAddress ?? '',
        notes: defaults?.inquiryNotes ?? '',
        supplierIds: [] as string[],
        lines: [newLine()],
    };
}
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
async function leaveInquiry() {
    const query = isEdit ? { id: editId.value } : {};
    if (!(await router.push({ name: 'purchase-inquiries', query }))) editVersion.value = undefined;
}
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
        ElMessage.warning(t('InquiryValidationFailed'));
        return;
    }
    if (files.value.length + retainedFiles.value.length > 3) {
        ElMessage.warning(t('InquiryAttachmentLimit'));
        return;
    }
    saving.value = true;
    const request = editRequest;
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
        // Another record can be opened while attachments are encoded or the save is pending.
        if (request !== editRequest || (isEdit && (!editId.value || !editVersion.value))) return;
        const inquiry = isEdit
            ? await purchaseInquiries.update({
                  ...draftInput,
                  id: editId.value,
                  version: editVersion.value,
                  retainAttachmentIds: retainedFiles.value.map((file) => file.id),
              })
            : await purchaseInquiries.create(draftInput);
        if (request !== editRequest) return;
        editVersion.value = undefined;
        Object.assign(draft, blank());
        files.value = [];
        retainedFiles.value = [];
        ElMessage.success(t(isEdit ? 'InquiryUpdated' : 'InquiryPublished'));
        await router.push({ name: 'purchase-inquiries', query: { id: inquiry.id } });
    } catch {
        // The API client reports request errors and form entries are retained.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <ProcurementPanel v-loading="editLoading" class="issue-panel inquiry-form-panel">
        <template #heading>
            <div class="page-heading">
                <span class="page-icon"><i class="fa-solid fa-file-circle-plus" aria-hidden="true"></i></span>
                <div>
                    <h1>{{ t(isEdit ? 'EditInquiry' : 'IssueInquiry') }}</h1>
                    <p>{{ t('IssueInquiryDescription') }}</p>
                </div>
            </div>
        </template>
        <template #actions>
            <el-button @click="leaveInquiry">
                <i class="fa-solid fa-arrow-left" aria-hidden="true"></i>
                {{ t(isEdit ? 'BackToInquiry' : 'BackToList') }}
            </el-button>
            <el-button v-if="isEdit && editError" @click="loadEdit">{{ t('Reload') }}</el-button>
            <el-button v-if="loadFailed" :loading="loading" @click="loadCatalogs">{{ t('RetryLoadCatalogs') }}</el-button>
        </template>
        <el-alert
            v-if="!loading && !loadFailed && (!products.length || !suppliers.length)"
            type="info"
            :closable="false"
            :title="t('CatalogsRequiredForInquiry')" />
        <el-alert v-if="isEdit && editError" :title="t(editError)" type="warning" :closable="false" />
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
                        <h2>{{ t('InquiryInformation') }}</h2>
                        <p>{{ t('InquiryRulesDescription') }}</p>
                    </div>
                </div>
                <div class="fields">
                    <div class="field span-5">
                        <span class="field-caption required">{{ t('InquirySubject') }}</span>
                        <el-input v-model="draft.title" maxlength="200" :placeholder="t('PurchasePurposePlaceholder')" />
                    </div>
                    <div class="field span-3">
                        <span class="field-caption required">{{ t('QuoteDeadline') }}</span>
                        <el-date-picker
                            v-model="draft.closesAt"
                            type="datetime"
                            value-format="YYYY-MM-DDTHH:mm:ss"
                            :placeholder="t('SelectDeadline')" />
                    </div>
                    <div class="field span-4">
                        <span class="field-caption">{{ t('DefaultInvitedSuppliers') }}</span>
                        <el-select
                            v-model="draft.supplierIds"
                            multiple
                            filterable
                            collapse-tags
                            collapse-tags-tooltip
                            :placeholder="t('DefaultSupplierPlaceholder')">
                            <el-option v-for="s in suppliers" :key="s.id" :label="s.name" :value="s.id" />
                        </el-select>
                    </div>
                    <div class="field span-3">
                        <span class="field-caption">{{ t('BiddingMethod') }}</span>
                        <el-select v-model="draft.sealedBids">
                            <el-option :value="false" :label="t('OpenBid')" />
                            <el-option :value="true" :label="t('SealedBidDescription')" />
                        </el-select>
                    </div>
                    <div class="field span-5">
                        <span class="field-caption">{{ t('DeliveryAddress') }}</span>
                        <el-input
                            v-model="draft.deliveryAddress"
                            maxlength="256"
                            :placeholder="t('DeliveryAddressPlaceholder')" />
                    </div>
                    <div class="field span-4 invoice-field">
                        <span class="field-caption">{{ t('InvoiceRequirement') }}</span>
                        <el-checkbox v-model="draft.requiresInvoice">{{ t('RequireSupplierInvoice') }}</el-checkbox>
                    </div>
                    <div class="field span-7">
                        <span class="field-caption">{{ t('InquiryNotes') }}</span>
                        <el-input
                            v-model="draft.notes"
                            type="textarea"
                            :rows="3"
                            maxlength="2000"
                            :placeholder="t('InquiryNotesPlaceholder')" />
                    </div>
                    <div class="field span-5">
                        <span class="field-caption">{{ t('TechnicalAttachments') }}</span>
                        <label class="upload-zone">
                            <input type="file" multiple @change="chooseFiles" />
                            <i class="fa-solid fa-cloud-arrow-up" aria-hidden="true"></i>
                            <span>
                                <strong>{{ t('SelectFiles') }}</strong>
                                <small>{{ t('AttachmentUploadLimit') }}</small>
                            </span>
                        </label>
                        <div v-if="retainedFiles.length || files.length" class="file-list">
                            <div v-for="file in retainedFiles" :key="file.id" class="file-item">
                                <ProcurementAttachment :file="file" show-action />
                                <button
                                    type="button"
                                    class="remove-file"
                                    :aria-label="t('RemoveFile', undefined, file.fileName)"
                                    @click="retainedFiles = retainedFiles.filter((item) => item.id !== file.id)">
                                    {{ t('Remove') }}
                                </button>
                            </div>
                            <div v-for="(file, index) in files" :key="file.name + index" class="file-item">
                                <ProcurementAttachment :file="file" show-action />
                                <button
                                    type="button"
                                    class="remove-file"
                                    :aria-label="t('RemoveFile', undefined, file.name)"
                                    @click="files.splice(index, 1)">
                                    {{ t('Remove') }}
                                </button>
                            </div>
                        </div>
                    </div>
                </div>
            </section>
            <section class="form-section details-section">
                <div class="section-heading">
                    <span class="section-number">02</span>
                    <div>
                        <h2>{{ t('InquiryDetails') }}</h2>
                        <p>{{ t('InquiryLinesDescription') }}</p>
                    </div>
                    <span class="line-count">{{ t('ProductCount', undefined, draft.lines.length) }}</span>
                </div>
                <div v-for="(line, index) in draft.lines" :key="line.key" class="line-entry">
                    <div class="line-heading">
                        <strong>{{ t('InquiryLine', undefined, String(index + 1).padStart(2, '0')) }}</strong>
                        <el-button
                            text
                            type="danger"
                            :disabled="draft.lines.length === 1"
                            @click="draft.lines.splice(index, 1)">
                            {{ t('Remove') }}
                        </el-button>
                    </div>
                    <div class="line-fields">
                        <div class="field line-product">
                            <span class="field-caption required">{{ t('ProductSpecification') }}</span>
                            <el-select v-model="line.productId" filterable :placeholder="t('SelectProduct')">
                                <el-option
                                    v-for="p in products"
                                    :key="p.id"
                                    :value="p.id"
                                    :label="[p.name, p.material, p.specification].join(' · ')" />
                            </el-select>
                        </div>
                        <div class="field line-quantity">
                            <span class="field-caption required">{{ t('RequiredQuantity') }}</span>
                            <div class="quantity-control">
                                <el-input-number
                                    v-model="line.quantity"
                                    :aria-label="t('Quantity')"
                                    :min="0.0001"
                                    :precision="4"
                                    :controls="false" />
                                <span>{{ products.find((p) => p.id === line.productId)?.unit || t('Unit') }}</span>
                            </div>
                        </div>
                        <div class="field">
                            <span class="field-caption">{{ t('RequiredDeliveryDate') }}</span>
                            <el-date-picker
                                v-model="line.delivery"
                                type="date"
                                value-format="YYYY-MM-DD"
                                :placeholder="t('SelectDate')" />
                        </div>
                        <div class="field">
                            <span class="field-caption">{{ t('LineInvitedSuppliers') }}</span>
                            <el-select
                                v-model="line.supplierIds"
                                multiple
                                filterable
                                collapse-tags
                                collapse-tags-tooltip
                                :placeholder="t('UseDefaultSuppliers')">
                                <el-option v-for="s in suppliers" :key="s.id" :label="s.name" :value="s.id" />
                            </el-select>
                        </div>
                    </div>
                </div>
                <el-button class="add-line" plain @click="draft.lines.push(newLine())">
                    <i class="fa-solid fa-plus" aria-hidden="true"></i>
                    {{ t('AddInquiryLine') }}
                </el-button>
            </section>
            <div class="form-actions">
                <span>{{ t('InquiryPublicationHint') }}</span>
                <el-button @click="leaveInquiry">
                    {{ t('Cancel') }}
                </el-button>
                <el-button
                    type="primary"
                    native-type="submit"
                    :loading="saving"
                    :disabled="loading || loadFailed || !products.length || !suppliers.length">
                    {{ t(isEdit ? 'SaveChanges' : 'IssueInquiry') }}
                </el-button>
            </div>
        </form>
    </ProcurementPanel>
</template>
<style scoped src="../../components/procurement-panel/inquiry-form.css"></style>
<style scoped>
.issue-panel :deep(.procurement-body) {
    padding: 0 24px 24px;
}
.issue-panel :deep(.procurement-body > .el-alert:first-child) {
    margin-top: 16px;
}
.issue-panel :deep(.business-form) {
    max-width: 1680px;
    padding: 0;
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
    background: var(--el-color-primary-light-9);
    color: var(--app-accent);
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
.required::after {
    content: ' *';
    color: var(--el-color-danger);
}
.invoice-field .el-checkbox {
    min-height: 40px;
    padding: 0 12px;
    border: 1px solid var(--md-outline-variant);
    border-radius: 7px;
    margin: 0;
}
.upload-zone {
    display: flex;
    align-items: center;
    gap: 12px;
    min-height: 68px;
    padding: 10px 14px;
    border: 1px dashed var(--el-color-primary-light-5);
    border-radius: 8px;
    background: var(--app-canvas);
    color: var(--app-accent);
    cursor: pointer;
}
.upload-zone:hover {
    border-color: var(--app-accent);
    background: var(--el-color-primary-light-9);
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
    background: var(--app-canvas);
    font-size: 12px;
}
.file-item :deep(.attachment-file) {
    flex: 1;
    min-width: 0;
    padding: 0;
    border: 0;
    background: transparent;
}
.file-item :deep(.attachment-file span) {
    flex: 1;
    color: var(--app-text);
}
.remove-file {
    flex: none;
    padding: 5px 4px;
    border: 0;
    background: transparent;
    color: var(--app-muted);
    cursor: pointer;
    font: inherit;
}
.remove-file:hover {
    color: var(--el-color-danger);
}
.details-section {
    padding-bottom: 22px;
}
.line-entry {
    padding: 16px 18px;
    border: 1px solid var(--app-border);
    border-radius: 9px;
    background: color-mix(in srgb, var(--app-canvas) 45%, var(--app-surface));
    margin-bottom: 10px;
}
.line-heading {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 16px;
}
.line-heading strong {
    color: var(--app-text);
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
    border: 1px dashed var(--el-color-primary-light-5);
    border-radius: 7px;
    background: var(--app-canvas);
    color: var(--app-accent);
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
