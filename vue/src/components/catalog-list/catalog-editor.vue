<script setup lang="ts">
import { ref } from 'vue';
import { ElMessage } from 'element-plus';
import { useSupplierActivationLink } from '../../composables/supplier-activation-link';
import { permitted } from '../../api';
import { z } from 'zod';
import { productSchema, supplierSchema, units, type Product } from '../../api/procurement';
import { catalogApi, renewSupplierActivation, type ProductArchive, type SupplierArchive } from '../../api/catalog';
const props = defineProps<{ kind: 'products' | 'suppliers' }>();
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
        ElMessage.warning('请填写名称及必填字段，并核对单件重量');
        return;
    }
    const userName = form.value.loginName.trim();
    const emailAddress = form.value.emailAddress.trim();
    if (accountMode.value !== 'none' && (!userName || userName.length > 256)) {
        ElMessage.warning('请输入有效的登录名');
        return;
    }
    if (accountMode.value === 'new' && !z.email().max(256).safeParse(emailAddress).success) {
        ElMessage.warning('请输入有效的联系人邮箱');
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
        ElMessage.success('档案已保存');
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
        :title="(form.id ? '编辑' : '新建') + (kind === 'products' ? '产品' : '厂商')"
        width="610px">
        <el-form class="catalog-form" :disabled="saving" novalidate label-position="top" @submit.prevent="save">
            <el-form-item label="名称" required><el-input v-model="form.name" /></el-form-item>
            <template v-if="kind === 'products'">
                <el-form-item label="材质" required><el-input v-model="form.material" /></el-form-item>
                <el-form-item label="规格" required><el-input v-model="form.specification" /></el-form-item>
                <el-form-item label="计价单位">
                    <el-select v-model="form.unit">
                        <el-option v-for="unit in units" :key="unit" :value="unit" />
                    </el-select>
                </el-form-item>
                <el-form-item label="单件重量 (kg/件)">
                    <el-input-number v-model="form.kgPerPiece" :min="0" :precision="4" />
                </el-form-item>
                <el-form-item label="图号 / 版本"><el-input v-model="form.drawing" /></el-form-item>
            </template>
            <template v-else>
                <el-form-item label="联系人" required><el-input v-model="form.contact" /></el-form-item>
                <el-form-item label="联系方式" required><el-input v-model="form.phone" /></el-form-item>
                <el-form-item label="供应 / 加工能力" required><el-input v-model="form.capabilities" /></el-form-item>
                <el-form-item label="结算条件"><el-input v-model="form.terms" /></el-form-item>
            </template>
            <div v-if="kind === 'suppliers' && (form.accountLinked || canManageAccounts())" class="account-settings">
                <h3>报价账号</h3>
                <div v-if="form.accountLinked">
                    <span>{{ form.accountUserName }}</span>
                    <el-tag v-if="form.activationPending" size="small" type="warning">待激活</el-tag>
                    <el-button
                        v-if="form.activationPending && canManageAccounts()"
                        link
                        type="primary"
                        @click="renewActivation">
                        重新生成激活链接
                    </el-button>
                </div>
                <template v-else>
                    <el-form-item label="开通方式">
                        <el-radio-group v-model="accountMode">
                            <el-radio value="new">新建账号</el-radio>
                            <el-radio value="existing">绑定已有账号</el-radio>
                            <el-radio value="none">暂不开通</el-radio>
                        </el-radio-group>
                    </el-form-item>
                    <el-form-item v-if="accountMode !== 'none'" label="登录名" required>
                        <el-input
                            v-model="form.loginName"
                            :placeholder="
                                accountMode === 'existing' ? '输入已有 Supplier 账号的登录名' : '例如 s001'
                            " />
                    </el-form-item>
                    <el-form-item v-if="accountMode === 'new'" label="联系人邮箱" required>
                        <el-input v-model="form.emailAddress" type="email" />
                    </el-form-item>
                </template>
            </div>
            <div class="catalog-actions">
                <el-button @click="visible = false">取消</el-button>
                <el-button type="primary" native-type="submit" :loading="saving">保存</el-button>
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
