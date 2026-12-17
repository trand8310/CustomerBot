<script setup lang="ts">
import { computed, onActivated, reactive, ref } from 'vue';
import { ElMessage } from 'element-plus';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import { z } from 'zod';
import { state, t } from '../../api';
import { supplierMemberApi, type SupplierMember } from '../../api/supplier-members';
import { passwordSchema } from '../../composables/validation';
import { useSupplierActivationLink } from '../../composables/supplier-activation-link';

const rows = ref<SupplierMember[]>([]);
const busy = ref(false);
const saving = ref(false);
const failed = ref(false);
const visible = ref(false);
const editing = ref<SupplierMember>();
const directCreation = ref(false);
const loginPrefix = computed(() =>
    state.supplierAccess?.primaryUserName ? state.supplierAccess.primaryUserName + '.' : ''
);
const maxAccountLength = computed(() => 256 - loginPrefix.value.length);
const initialPassword = ref('');
const confirmPassword = ref('');

function clearPasswords() {
    initialPassword.value = '';
    confirmPassword.value = '';
}
const showActivationLink = useSupplierActivationLink();
const blank = () => ({ name: '', userName: '', emailAddress: '', canQuote: false, isActive: false });
const draft = reactive(blank());
const memberSchema = computed(() =>
    z.object({
        name: z.string().trim().min(1).max(64),
        userName: z.string().trim().min(1).max(maxAccountLength.value),
        emailAddress: z.email().max(256),
        canQuote: z.boolean(),
    })
);

async function load() {
    if (busy.value) return;
    busy.value = true;
    try {
        rows.value = await supplierMemberApi.list();
        failed.value = false;
    } catch {
        rows.value = [];
        failed.value = true;
    } finally {
        busy.value = false;
    }
}
onActivated(load);

function open(member?: SupplierMember, direct = false) {
    clearPasswords();
    directCreation.value = direct;
    editing.value = member;
    Object.assign(draft, blank(), member);
    visible.value = true;
}

async function save() {
    if (saving.value) return;
    const parsed = memberSchema.value.safeParse({ ...draft, emailAddress: draft.emailAddress.trim() });
    if (!parsed.success) {
        ElMessage.warning(t('MemberValidationFailed'));
        return;
    }
    if (
        directCreation.value &&
        (!passwordSchema.safeParse(initialPassword.value).success || initialPassword.value !== confirmPassword.value)
    ) {
        ElMessage.warning(t('MemberPasswordValidationFailed'));
        return;
    }
    saving.value = true;
    try {
        const member = editing.value
            ? await supplierMemberApi.update({
                  id: editing.value.id,
                  canQuote: draft.canQuote,
                  isActive: draft.isActive,
              })
            : await supplierMemberApi.create({
                  ...parsed.data,
                  initialPassword: directCreation.value ? initialPassword.value : undefined,
              });
        clearPasswords();
        visible.value = false;
        ElMessage.success(editing.value ? t('MemberUpdated') : t('LoginName') + ': ' + member.userName);
        await load();
        await showActivationLink(member, member.userName);
    } catch {
        // The API client reports the error and the dialog retains entered values.
    } finally {
        saving.value = false;
    }
}

async function renew(id: number) {
    if (saving.value) return;
    saving.value = true;
    try {
        const member = await supplierMemberApi.renewActivation(id);
        await showActivationLink(member, member.userName);
    } catch {
        // The API client reports the error.
    } finally {
        saving.value = false;
    }
}
</script>
<template>
    <section class="panel">
        <header class="card-heading member-heading">
            <h2>{{ t('MemberManagement') }}</h2>
            <div>
                <el-button :loading="busy" @click="load">{{ t('Refresh') }}</el-button>
                <el-button :disabled="busy || saving || failed" @click="open()">{{ t('InviteMember') }}</el-button>
                <el-button type="primary" :disabled="busy || saving || failed" @click="open(undefined, true)">
                    {{ t('CreateDirectly') }}
                </el-button>
            </div>
        </header>
        <VxeTable
            v-loading="busy"
            border
            size="small"
            :data="rows"
            :empty-text="failed ? t('MemberListLoadFailed') : t('NoMembers')">
            <VxeColumn field="name" :title="t('Name')" min-width="120" />
            <VxeColumn field="userName" :title="t('LoginName')" min-width="120" />
            <VxeColumn field="emailAddress" :title="t('Email')" min-width="180" show-overflow />
            <VxeColumn :title="t('QuotePermission')" width="115">
                <template #default="{ row }">{{ row.canQuote ? t('CanQuote') : t('ViewOnly') }}</template>
            </VxeColumn>
            <VxeColumn :title="t('Status')" width="105">
                <template #default="{ row }">
                    <el-tag :type="row.activationPending ? 'warning' : row.isActive ? 'success' : 'info'" size="small">
                        {{ row.activationPending ? t('PendingActivation') : row.isActive ? t('Enabled') : t('Disabled') }}
                    </el-tag>
                </template>
            </VxeColumn>
            <VxeColumn :title="t('Actions')" min-width="175">
                <template #default="{ row }">
                    <el-button link type="primary" :disabled="saving" @click="open(row)">{{ t('Edit') }}</el-button>
                    <el-button
                        v-if="row.activationPending"
                        link
                        type="primary"
                        :disabled="saving"
                        @click="renew(row.id)">
                        {{ t('RegenerateActivationLink') }}
                    </el-button>
                </template>
            </VxeColumn>
        </VxeTable>
        <el-dialog
            v-model="visible"
            :title="t(editing ? 'EditMember' : directCreation ? 'CreateMemberDirectly' : 'InviteMember')"
            @closed="clearPasswords"
            width="480px"
            :show-close="!saving"
            :close-on-click-modal="!saving"
            :close-on-press-escape="!saving">
            <el-form label-position="top" :disabled="saving" @submit.prevent="save">
                <el-form-item :label="t('Name')" required>
                    <el-input v-model="draft.name" :disabled="!!editing" maxlength="64" />
                </el-form-item>
                <el-form-item :label="t(editing ? 'LoginName' : 'SubAccountName')" required>
                    <el-input
                        v-model="draft.userName"
                        :disabled="!!editing"
                        :maxlength="editing ? 256 : maxAccountLength">
                        <template v-if="!editing && loginPrefix" #prepend>{{ loginPrefix }}</template>
                    </el-input>
                    <span v-if="!editing && loginPrefix" class="login-hint">{{ t('LoginNamePrefixHint') }}</span>
                </el-form-item>
                <el-form-item :label="t('Email')" required>
                    <el-input v-model="draft.emailAddress" :disabled="!!editing" maxlength="256" />
                </el-form-item>
                <template v-if="directCreation">
                    <el-form-item :label="t('InitialPassword')" required>
                        <el-input
                            v-model="initialPassword"
                            type="password"
                            show-password
                            autocomplete="new-password"
                            maxlength="32" />
                    </el-form-item>
                    <el-form-item :label="t('ConfirmInitialPassword')" required>
                        <el-input
                            v-model="confirmPassword"
                            type="password"
                            show-password
                            autocomplete="new-password"
                            maxlength="32" />
                    </el-form-item>
                </template>
                <el-form-item :label="t('QuotePermission')">
                    <el-radio-group v-model="draft.canQuote">
                        <el-radio :value="false">{{ t('ViewOnly') }}</el-radio>
                        <el-radio :value="true">{{ t('CanQuote') }}</el-radio>
                    </el-radio-group>
                </el-form-item>
                <el-form-item v-if="editing && !editing.activationPending" :label="t('AccountStatus')">
                    <el-switch v-model="draft.isActive" :active-text="t('Enable')" :inactive-text="t('Disable')" />
                </el-form-item>
            </el-form>
            <template #footer>
                <el-button :disabled="saving" @click="visible = false">{{ t('Cancel') }}</el-button>
                <el-button type="primary" :loading="saving" @click="save">{{ t('Save') }}</el-button>
            </template>
        </el-dialog>
    </section>
</template>
<style scoped>
.member-heading {
    justify-content: space-between;
    gap: 12px;
    flex-wrap: wrap;
}
.login-hint {
    color: var(--app-muted);
    font-size: 12px;
}
.member-heading h2 {
    margin: 0;
    font-size: 16px;
}
</style>
