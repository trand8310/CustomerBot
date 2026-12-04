<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute } from 'vue-router';
import { ElMessage } from 'element-plus';
import { setCookie, t } from '../../api';
import { activateSupplierAccount } from '../../api/catalog';

const route = useRoute();
const params = new URLSearchParams(route.hash.slice(1));
const token = params.get('token') || '';
const tenant = params.get('tenant');
const tenantId = tenant === null ? null : Number(tenant);
const valid = /^[A-F0-9]{64}$/.test(token) && (tenantId === null || (Number.isSafeInteger(tenantId) && tenantId > 0));
const password = ref('');
const confirmation = ref('');
const busy = ref(false);
const activated = ref(false);
const acceptable = computed(() => /^(?=.*\d)(?=.*[a-z])(?=.*[A-Z])[0-9a-zA-Z!@#$%^&*()]{8,32}$/.test(password.value));

async function activate() {
    if (!valid || busy.value || activated.value) return;
    if (!acceptable.value || password.value !== confirmation.value) {
        ElMessage.warning(t('SupplierActivationPasswordValidation'));
        return;
    }
    busy.value = true;
    try {
        await activateSupplierAccount({ token, tenantId, password: password.value });
        password.value = confirmation.value = '';
        history.replaceState(history.state, '', location.pathname);
        activated.value = true;
    } catch {
        // The API client shows the activation error.
    } finally {
        busy.value = false;
    }
}

function chooseTenant() {
    if (tenantId === null) setCookie('Abp.TenantId', '', 0);
    else setCookie('Abp.TenantId', tenantId);
}
</script>
<template>
    <div class="login-wrap">
        <section class="panel activation-panel">
            <h1>{{ t('SupplierAccountActivation') }}</h1>
            <template v-if="activated">
                <p>{{ t('SupplierAccountActivated') }}</p>
                <a :href="$router.resolve({ name: 'login' }).href" @click="chooseTenant">{{ t('GoToLogin') }}</a>
            </template>
            <p v-else-if="!valid">{{ t('SupplierActivationLinkInvalid') }}</p>
            <el-form v-else label-position="top" :disabled="busy" @submit.prevent="activate">
                <p>{{ t('PasswordsMustBeAtLeast8CharactersContainLowercaseUppercaseNumber') }}</p>
                <el-form-item :label="t('NewPassword')">
                    <el-input v-model="password" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-form-item :label="t('ConfirmPassword')">
                    <el-input v-model="confirmation" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-button type="primary" native-type="submit" :loading="busy">{{ t('SetPasswordAndActivate') }}</el-button>
            </el-form>
        </section>
    </div>
</template>
<style scoped>
.activation-panel {
    width: min(100%, 440px);
}
.activation-panel h1 {
    margin-top: 0;
}
</style>
