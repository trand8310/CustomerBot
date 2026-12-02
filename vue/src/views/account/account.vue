<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { state, hasSupplierRole, initialize, setCookie, t } from '../../api';
import { initializeNavigation } from '../../router/navigation';
import { accountApi } from '../../api/account';
import { useValidation } from '../../composables/validation';
import { changeLanguage } from '../../composables/language';
import { startNotifications } from '../../services/notifications';
import ChangeTenantDialog from './change-tenant-dialog.vue';

const route = useRoute(),
    router = useRouter(),
    page = computed(() => String(route.name)),
    busy = ref(false),
    tenantDialog = ref(false),
    formRef = ref<any>(),
    form = ref<any>({ userNameOrEmailAddress: route.query.account ?? '' });

const { rules, requiredRule } = useValidation(form);

watch(
    () => route.path,
    () => {
        form.value = {};
    }
);

async function login() {
    await formRef.value.validate();
    busy.value = true;
    try {
        const r = await accountApi.authenticate({
            userNameOrEmailAddress: form.value.userNameOrEmailAddress,
            password: form.value.password,
            rememberClient: !!form.value.rememberMe,
        });
        const age = form.value.rememberMe ? r.expireInSeconds : undefined;
        setCookie('Abp.AuthToken', r.accessToken, age);
        setCookie('enc_auth_token', r.encryptedAccessToken, age);
        await initialize();
        if (hasSupplierRole()) {
            location.replace(router.resolve('/app/supplier-inquiries').href);
            return;
        }
        await initializeNavigation();
        startNotifications();
        const redirect =
            typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/app/')
                ? route.query.redirect
                : { name: 'app' };
        await router.push(redirect);
    } finally {
        busy.value = false;
    }
}

async function register() {
    await formRef.value.validate();
    busy.value = true;
    try {
        const r = await accountApi.register(form.value);
        if (r.canLogin) {
            form.value.userNameOrEmailAddress = form.value.userName;
            await login();
        } else {
            ElMessage.success(t('SuccessfullyRegistered', '注册成功'));
            router.push('/account/login');
        }
    } finally {
        busy.value = false;
    }
}
</script>
<template>
    <div>
        <main class="account-shell">
            <section class="brand-stage">
                <div class="brand-wordmark">
                    <i class="fa-solid fa-industry" aria-hidden="true"></i>
                    {{ t('QuotationManagementSystem', '报价管理系统') }}
                </div>
                <div class="drawing" aria-hidden="true">
                    <div class="beam">
                        <div v-for="part in ['upper', 'web', 'lower']" :key="part" class="beam-part" :class="part">
                            <span class="front"></span>
                            <span class="face-top"></span>
                            <span class="face-side"></span>
                        </div>
                    </div>
                </div>
            </section>
            <section class="form-stage">
                <div class="account-tools">
                    <el-select
                        v-if="state.config?.localization?.languages?.length"
                        :model-value="state.config.localization.currentLanguage?.name"
                        @change="changeLanguage"
                        :aria-label="t('Language', '语言')"
                        class="language-picker">
                        <el-option
                            v-for="l in state.config.localization.languages.filter((x) => !x.isDisabled)"
                            :key="l.name"
                            :label="l.displayName"
                            :value="l.name" />
                    </el-select>
                </div>
                <div class="account-card">
                    <div class="account-heading">
                        <h1>{{ page === 'login' ? t('LogIn', '登录') : t('Register', '注册') }}</h1>
                    </div>
                    <div v-if="state.config?.multiTenancy?.isEnabled" class="tenant-line">
                        {{ t('CurrentTenant', '当前租户') }}：{{
                            state.session?.tenant?.tenancyName || t('NotSelected', '未选择')
                        }}
                        <el-button link type="primary" @click="tenantDialog = true">
                            {{ t('Change', '切换') }}
                        </el-button>
                    </div>
                    <el-form
                        ref="formRef"
                        label-position="top"
                        :model="form"
                        :rules="{ ...rules, password: [requiredRule] }"
                        @submit.prevent="page === 'login' ? login() : register()">
                        <template v-if="page === 'register'">
                            <el-form-item prop="name">
                                <el-input v-model="form.name" maxlength="64" :placeholder="t('PersonName', '姓名')" />
                            </el-form-item>
                            <el-form-item prop="userName">
                                <el-input v-model="form.userName" :placeholder="t('UserName', '用户名')" />
                            </el-form-item>
                            <el-form-item prop="emailAddress">
                                <el-input v-model="form.emailAddress" :placeholder="t('EmailAddress', '邮箱')" />
                            </el-form-item>
                        </template>
                        <el-form-item
                            v-else
                            prop="userNameOrEmailAddress"
                            :label="t('UserNameOrEmail', '用户名或邮箱')">
                            <el-input
                                v-model="form.userNameOrEmailAddress"
                                autocomplete="username"
                                :placeholder="t('UserNameOrEmail', '用户名或邮箱')" />
                        </el-form-item>
                        <el-form-item prop="password" :label="t('Password', '密码')">
                            <el-input
                                v-model="form.password"
                                type="password"
                                :autocomplete="page === 'login' ? 'current-password' : 'new-password'"
                                show-password
                                :placeholder="t('Password', '密码')" />
                        </el-form-item>
                        <el-checkbox v-if="page === 'login'" v-model="form.rememberMe">
                            {{ t('RememberMe', '记住我') }}
                        </el-checkbox>
                        <el-button class="login-button" type="primary" native-type="submit" :loading="busy">
                            {{ page === 'login' ? t('LogIn', '登录') : t('Register', '注册') }}
                        </el-button>
                    </el-form>
                    <div class="login-links">
                        <router-link
                            v-if="page !== 'login' || state.session?.tenant"
                            :to="page === 'login' ? '/account/register' : '/account/login'">
                            {{ page === 'login' ? t('Register', '注册') : t('Back', '返回') }}
                        </router-link>
                    </div>
                </div>
            </section>
        </main>
        <ChangeTenantDialog v-model="tenantDialog" />
    </div>
</template>
<style scoped>
.account-shell {
    min-height: 100dvh;
    display: grid;
    grid-template-columns: minmax(0, 1.1fr) minmax(0, 1fr);
    background: #fbfcfd;
}
.brand-stage {
    position: relative;
    overflow: hidden;
    isolation: isolate;
    color: #fff;
    background-color: #17365a;
    background-image:
        linear-gradient(90deg, #adccec12 1px, transparent 1px), linear-gradient(#adccec12 1px, transparent 1px),
        linear-gradient(135deg, #102746, #234c77);
    background-size:
        32px 32px,
        32px 32px,
        100% 100%;
}
.brand-wordmark {
    position: relative;
    z-index: 1;
    display: flex;
    align-items: center;
    gap: 14px;
    padding: clamp(28px, 4vw, 70px);
    font-size: clamp(22px, 2.2vw, 34px);
    font-weight: 600;
    letter-spacing: 0.04em;
}
.brand-wordmark i {
    color: #b4d6ff;
}
.drawing {
    position: absolute;
    inset: 15% 0 0;
    display: grid;
    place-items: center;
    container-type: inline-size;
}
.beam {
    --width: clamp(110px, 29cqw, 240px);
    --height: calc(var(--width) * 1.12);
    --length: calc(var(--width) * 1.4);
    width: var(--width);
    height: var(--height);
    position: relative;
    transform-style: preserve-3d;
    transform: rotateX(-19deg) rotateY(-42deg);
}
.beam-part {
    --thickness: calc(var(--height) * 0.1);
    position: absolute;
    inset-inline: 0;
    height: var(--thickness);
    transform-style: preserve-3d;
}
.upper {
    top: 0;
}
.lower {
    bottom: 0;
}
.web {
    --thickness: calc(var(--height) * 0.8);
    top: 10%;
    inset-inline: 45%;
}
.beam-part span {
    position: absolute;
    border: 1px solid #d5e8ff80;
}
.front {
    inset: 0;
    background: linear-gradient(120deg, #e1e9ee, #91a8ba);
    transform: translateZ(calc(var(--length) / 2));
}
.face-top {
    inset: 0 0 auto;
    height: var(--length);
    background: linear-gradient(100deg, #a4b9ca, #d0dce5);
    transform-origin: top;
    transform: translateZ(calc(var(--length) / -2)) rotateX(90deg);
}
.face-side {
    top: 0;
    left: 100%;
    height: 100%;
    width: var(--length);
    transform-origin: left;
    transform: translateZ(calc(var(--length) / 2)) rotateY(90deg);
    background: linear-gradient(110deg, #5a768e, #829aab);
}
.form-stage {
    position: relative;
    display: grid;
    place-items: center;
    padding: 96px clamp(28px, 6vw, 110px);
}
.account-tools {
    position: absolute;
    top: 24px;
    right: clamp(24px, 3vw, 56px);
}
.language-picker {
    width: 140px;
}
.account-card {
    width: 100%;
    max-width: 380px;
}
.account-heading h1 {
    margin: 0 0 28px;
    font-size: clamp(28px, 2.4vw, 38px);
    font-weight: 650;
    line-height: 1.2;
    color: var(--app-text);
}
.tenant-line {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 4px;
    padding: 10px 12px;
    background: #eef3fa;
    border-radius: 8px;
    color: var(--app-muted);
    margin-bottom: 20px;
}
.tenant-line button {
    margin-inline-start: auto;
}
.account-card :deep(.el-input__wrapper) {
    min-height: 44px;
    padding-inline: 14px;
}
.account-card :deep(.el-form-item__label) {
    font-weight: 550;
}
.login-button {
    width: 100%;
    height: 44px;
    margin-top: 12px;
    font-weight: 600;
}
.login-links {
    display: flex;
    justify-content: center;
    gap: 16px;
    text-align: center;
    margin-top: 16px;
}
@media (max-width: 760px) {
    .account-shell {
        grid-template-columns: 1fr;
        grid-template-rows: auto 1fr;
    }
    .brand-stage {
        min-height: 0;
    }
    .brand-wordmark {
        padding: 20px 24px;
        font-size: 21px;
    }
    .drawing {
        display: none;
    }
    .form-stage {
        padding: 72px 24px 44px;
        align-items: start;
    }
    .account-tools {
        top: 16px;
        right: 24px;
    }
}
</style>
