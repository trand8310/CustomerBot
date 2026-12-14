<script setup lang="ts">
import { ref } from 'vue';
import { ElMessage } from 'element-plus';
import { useSupplierActivationLink } from '../../composables/supplier-activation-link';
import { permitted, t } from '../../api';
import { z } from 'zod';
import { productSchema, supplierSchema, units, type Product } from '../../api/procurement';
import { catalogApi, renewSupplierActivation, type ProductArchive, type SupplierArchive } from '../../api/catalog';
import { useBusinessPreferencesStore } from '../../store/business-preferences';
const props = defineProps<{ kind: 'products' | 'suppliers' }>();
const business = useBusinessPreferencesStore();
const emit = defineEmits<{ saved: [] }>();
const visible = ref(false);
const saving = ref(false);
const showActivationLink = useSupplierActivationLink();
const accountMode = ref<'new' | 'existing' | 'none'>('none');
const canManageAccounts = () => permitted('Pages.Administration.Users');
const blank = () => ({
    id: null as number | null,
    name: '',
    material: '',
    specification: '',
    unit: '件' as Product['unit'],
    drawing: '',
    kgPerPiece: null as number | null,
    contact: '',
    phone: '',
    capabilities: '',
    terms: '',
    accountLinked: false,
    activationPending: false,
    accountUserName: '',
    loginName: '',
    emailAddress: '',
});
const form = ref(blank());
function open(row?: ProductArchive | SupplierArchive) {
    form.value = { ...blank(), ...row };
    if (!row && props.kind === 'products') form.value.unit = business.defaults.productUnit;
    if (!row && props.kind === 'suppliers') form.value.terms = business.defaults.paymentTerms;
    accountMode.value = !row && props.kind === 'suppliers' && canManageAccounts() ? 'new' : 'none';
    visible.value = true;
}
async function save() {
    if (saving.value) return;
    const result = (props.kind === 'products' ? productSchema : supplierSchema).safeParse({
        ...form.value,
        kgPerPiece: form.value.kgPerPiece ?? null,
        drawing: form.value.drawing ?? '',
        terms: form.value.terms ?? '',
    });
    if (!result.success) {
        ElMessage.warning(t('CatalogValidationFailed'));
        return;
    }
    const userName = form.value.loginName.trim();
    const emailAddress = form.value.emailAddress.trim();
    if (accountMode.value !== 'none' && (!userName || userName.length > 256)) {
        ElMessage.warning(t('InvalidLoginName'));
        return;
    }
    if (accountMode.value === 'new' && !z.email().max(256).safeParse(emailAddress).success) {
        ElMessage.warning(t('InvalidContactEmail'));
        return;
    }
    const account =
        accountMode.value === 'none'
            ? undefined
            : {
                  userName,
                  useExisting: accountMode.value === 'existing',
                  emailAddress: accountMode.value === 'new' ? emailAddress : undefined,
              };
    saving.value = true;
    try {
        const api = catalogApi[props.kind];
        const resultPayload = { ...result.data, account };
        const saved: SupplierArchive | undefined =
            form.value.id === null
                ? await api.create(resultPayload)
                : await api.update({ ...resultPayload, id: form.value.id });
        visible.value = false;
        ElMessage.success(t('CatalogSaved'));
        emit('saved');
        if (saved?.activationToken) await showActivationLink(saved);
    } catch {
        // The API client reports the error and the dialog retains the entered values.
    } finally {
        saving.value = false;
    }
}
async function renewActivation() {
    if (form.value.id === null || saving.value) return;
    saving.value = true;
    try {
        await showActivationLink(await renewSupplierActivation(form.value.id));
    } catch {
        // The API client reports the error.
    } finally {
        saving.value = false;
    }
}
defineExpose({ open });
</script>
<template>
    <el-dialog
        v-model="visible"
        :show-close="!saving"
        :close-on-press-escape="!saving"
        :close-on-click-modal="!saving"
        :title="t(kind === 'products' ? (form.id ? 'EditProduct' : 'CreateProduct') : (form.id ? 'EditSupplier' : 'CreateSupplier'))"
        width="610px">
        <el-form class="catalog-form" :disabled="saving" novalidate label-position="top" @submit.prevent="save">
            <el-form-item :label="t('Name')" required><el-input v-model="form.name" /></el-form-item>
            <template v-if="kind === 'products'">
                <el-form-item :label="t('Material')" required><el-input v-model="form.material" /></el-form-item>
                <el-form-item :label="t('Specification')" required><el-input v-model="form.specification" /></el-form-item>
                <el-form-item :label="t('PricingUnit')">
                    <el-select v-model="form.unit">
                        <el-option v-for="unit in units" :key="unit" :value="unit" />
                    </el-select>
                </el-form-item>
                <el-form-item :label="t('WeightPerPiece')">
                    <el-input-number v-model="form.kgPerPiece" :min="0" :precision="4" />
                </el-form-item>
                <el-form-item :label="t('DrawingAndVersion')"><el-input v-model="form.drawing" /></el-form-item>
            </template>
            <template v-else>
                <el-form-item :label="t('ContactPerson')" required><el-input v-model="form.contact" /></el-form-item>
                <el-form-item :label="t('ContactInformation')" required><el-input v-model="form.phone" /></el-form-item>
                <el-form-item :label="t('SupplyCapabilities')" required><el-input v-model="form.capabilities" /></el-form-item>
                <el-form-item :label="t('PaymentTerms')"><el-input v-model="form.terms" /></el-form-item>
            </template>
            <div v-if="kind === 'suppliers' && (form.accountLinked || canManageAccounts())" class="account-settings">
                <h3>{{ t('QuotationAccount') }}</h3>
                <div v-if="form.accountLinked">
                    <span>{{ form.accountUserName }}</span>
                    <el-tag v-if="form.activationPending" size="small" type="warning">{{ t('PendingActivation') }}</el-tag>
                    <el-button
                        v-if="form.activationPending && canManageAccounts()"
                        link
                        type="primary"
                        @click="renewActivation">
                        {{ t('RegenerateActivationLink') }}
                    </el-button>
                </div>
                <template v-else>
                    <el-form-item :label="t('AccountSetupMode')">
                        <el-radio-group v-model="accountMode">
                            <el-radio value="new">{{ t('CreateAccount') }}</el-radio>
                            <el-radio value="existing">{{ t('LinkExistingAccount') }}</el-radio>
                            <el-radio value="none">{{ t('DoNotCreateAccount') }}</el-radio>
                        </el-radio-group>
                    </el-form-item>
                    <el-form-item v-if="accountMode !== 'none'" :label="t('LoginName')" required>
                        <el-input
                            v-model="form.loginName"
                            :placeholder="
                                t(accountMode === 'existing' ? 'ExistingSupplierLoginPlaceholder' : 'SupplierLoginExample')
                            " />
                    </el-form-item>
                    <el-form-item v-if="accountMode === 'new'" :label="t('ContactEmail')" required>
                        <el-input v-model="form.emailAddress" type="email" />
                    </el-form-item>
                </template>
            </div>
            <div class="catalog-actions">
                <el-button @click="visible = false">{{ t('Cancel') }}</el-button>
                <el-button type="primary" native-type="submit" :loading="saving">{{ t('Save') }}</el-button>
            </div>
        </el-form>
    </el-dialog>
</template>
<style scoped>
.catalog-form {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 16px 18px;
    padding-top: 8px;
}
.catalog-form :deep(.el-form-item) {
    margin: 0;
    min-width: 0;
}
.catalog-form :deep(.el-form-item:first-child),
.catalog-actions {
    grid-column: 1/-1;
}
.catalog-form :deep(.el-input-number) {
    width: 100%;
}
.account-settings {
    grid-column: 1 / -1;
    display: grid;
    gap: 12px;
    padding: 14px;
    border: 1px solid var(--app-border);
    border-radius: 8px;
}
.account-settings h3 {
    margin: 0;
    font-size: 15px;
}
.catalog-actions {
    display: flex;
    justify-content: flex-end;
    border-top: 1px solid var(--app-border);
    padding-top: 16px;
}
@media (max-width: 540px) {
    .catalog-form {
        grid-template-columns: minmax(0, 1fr);
    }
}
</style>
