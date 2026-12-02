<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute } from 'vue-router';
import { ElMessage } from 'element-plus';
import { setCookie } from '../../api';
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
        ElMessage.warning('请设置符合规则的密码，并确认两次输入一致。');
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
            <h1>激活报价账号</h1>
            <template v-if="activated">
                <p>账号已激活。请使用登录名和刚设置的密码登录。</p>
                <a :href="$router.resolve({ name: 'login' }).href" @click="chooseTenant">前往登录</a>
            </template>
            <p v-else-if="!valid">激活链接无效，请联系厂商管理员。</p>
            <el-form v-else label-position="top" :disabled="busy" @submit.prevent="activate">
                <p>密码须为 8–32 位，包含大写字母、小写字母和数字。</p>
                <el-form-item label="新密码">
                    <el-input v-model="password" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-form-item label="确认密码">
                    <el-input v-model="confirmation" type="password" show-password autocomplete="new-password" />
                </el-form-item>
                <el-button type="primary" native-type="submit" :loading="busy">设置密码并激活</el-button>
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
