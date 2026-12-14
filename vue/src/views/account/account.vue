<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { state, hasSupplierRole, initialize, setCookie, t } from '../../api';
import { initializeNavigation } from '../../router/navigation';
import { accountApi } from '../../api/account';
import { saveToken } from '../../api/auth';
import { useValidation } from '../../composables/validation';
import { useLanguageOptions } from '../../composables/language';
import { startNotifications } from '../../services/notifications';
import ChangeTenantDialog from './change-tenant-dialog.vue';

const products = [
    'AccountRinglock',
    'AccountSteelPlank',
    'AccountTubesCouplers',
    'AccountScaffoldAccessories',
    'AccountFormwork',
    'AccountNewScaffolding',
];

const route = useRoute(),
    router = useRouter(),
    page = computed(() => String(route.name)),
    busy = ref(false),
    tenantDialog = ref(false),
    formRef = ref<any>(),
    form = ref<any>({ userNameOrEmailAddress: route.query.account ?? '' });

const isLogin = computed(() => page.value === 'login');
const { rules, requiredRule } = useValidation(form);
const { languages, currentLanguage, changingLanguage, selectLanguage } = useLanguageOptions();

watch(
    () => route.path,
    () => {
        form.value = {};
    }
);

async function signIn(userNameOrEmailAddress: string) {
    const r = await accountApi.authenticate({
        userNameOrEmailAddress,
        password: form.value.password,
        rememberClient: !!form.value.rememberMe,
    });
    const age = form.value.rememberMe ? r.expireInSeconds : undefined;
    saveToken(r, !!form.value.rememberMe);
    setCookie('Abp.AuthToken', r.accessToken, age);
    setCookie('enc_auth_token', r.encryptedAccessToken, age);
    const switchingAccount = !!state.session?.user;
    await initialize();
    const redirect =
        typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/app/')
            ? route.query.redirect
            : { name: 'app' };
    if (switchingAccount || hasSupplierRole()) {
        // Rebuild the role-specific menu and notification connection for this account.
        location.replace(router.resolve(redirect).href);
        return;
    }
    await initializeNavigation();
    startNotifications();
    await router.push(redirect);
}

async function submit() {
    if (busy.value || !(await formRef.value.validate().catch(() => false))) return;
    busy.value = true;
    try {
        if (isLogin.value) {
            await signIn(form.value.userNameOrEmailAddress);
            return;
        }
        const r = await accountApi.register(form.value);
        if (r.canLogin) {
            await signIn(form.value.userName);
        } else {
            ElMessage.success(t('SuccessfullyRegistered', '注册成功'));
            await router.push('/account/login');
        }
    } catch {
        // The API displays the server response. Keep the form available for another attempt.
    } finally {
        busy.value = false;
    }
}
</script>
<template>
    <div class="account-page" :class="{ register: !isLogin }">
        <div class="factory" aria-hidden="true">
            <img src="./ringlock.webp" alt="" fetchpriority="high" />
        </div>
        <header class="account-header">
            <div class="wordmark">
                <svg viewBox="0 0 44 48" width="44" height="48" fill="none" aria-hidden="true">
                    <path d="M22 1 42 12.5 34 17 22 10 10 17 2 12.5Z" fill="#ffffff" />
                    <path d="M2 12.5 10 17v14L22 38v9L2 35.5z" fill="#d9dce0" />
                    <path d="M22 38 42 26.5v9L22 47z" fill="#f1f2f3" />
                    <path d="M14 19.5 22 15l8 4.5-8 4.6Z" fill="#ffffff" />
                    <path d="M14 19.5 22 24v9l-8-4.6Z" fill="#f6f7f8" />
                    <path d="M22 24 42 12.5v9L22 33z" fill="#c4c8ce" />
                </svg>
                <span class="product-name" lang="en">CustomerBot</span>
                <div class="product-type">
                    <span>{{ t('AccountIndustry') }}</span>
                    <span>{{ t('QuotationManagementSystem') }}</span>
                </div>
            </div>
            <el-dropdown
                v-if="languages.length"
                trigger="click"
                placement="bottom-end"
                popper-class="account-language-popover"
                :show-arrow="false"
                :disabled="changingLanguage"
                @command="selectLanguage">
                <button
                    type="button"
                    class="language-trigger"
                    :aria-label="
                        currentLanguage
                            ? `${t('Language', '语言')} · ${currentLanguage.displayName}`
                            : t('Language', '语言')
                    "
                    :aria-disabled="changingLanguage">
                    <svg
                        width="19"
                        height="19"
                        viewBox="0 0 24 24"
                        fill="none"
                        stroke="currentColor"
                        stroke-width="1.6"
                        aria-hidden="true">
                        <circle cx="12" cy="12" r="9.5" />
                        <ellipse cx="12" cy="12" rx="4" ry="9.5" />
                        <path d="M2.5 12h19" />
                    </svg>
                    <span class="language-name" dir="auto">
                        {{ currentLanguage?.displayName || t('Language', '语言') }}
                    </span>
                    <i class="fa-solid fa-chevron-down language-chevron" aria-hidden="true"></i>
                </button>
                <template #dropdown>
                    <el-dropdown-menu class="language-menu">
                        <el-dropdown-item
                            v-for="language in languages"
                            :key="language.name"
                            :command="language.name"
                            :aria-current="language.name === currentLanguage?.name ? 'true' : undefined">
                            <span class="language-option-name">
                                <img v-if="language.flag" :src="language.flag" class="language-flag" alt="" />
                                <i v-else class="fa-solid fa-globe language-globe" aria-hidden="true"></i>
                                <span :lang="language.locale" dir="auto">{{ language.displayName }}</span>
                            </span>
                            <i
                                v-if="language.name === currentLanguage?.name"
                                class="fa-solid fa-check language-check"
                                aria-hidden="true"></i>
                        </el-dropdown-item>
                    </el-dropdown-menu>
                </template>
            </el-dropdown>
        </header>
        <main class="account-shell">
            <div class="brand-intro">
                <h2>{{ t('AccountProductTitle') }}</h2>
                <ul class="product-list">
                    <li v-for="product in products" :key="product">{{ t(product) }}</li>
                </ul>
            </div>
            <section class="account-card" aria-labelledby="account-title">
                <header class="account-heading">
                    <h1 id="account-title">{{ t(isLogin ? 'AccountWelcome' : 'AccountCreate') }}</h1>
                    <p>{{ t(isLogin ? 'AccountSignInHint' : 'AccountCreateHint') }}</p>
                </header>
                <div v-if="state.config?.multiTenancy?.isEnabled" class="tenant-line">
                    <svg
                        viewBox="0 0 24 24"
                        width="18"
                        height="18"
                        fill="none"
                        stroke="currentColor"
                        stroke-width="1.6"
                        stroke-linecap="round"
                        stroke-linejoin="round"
                        aria-hidden="true">
                        <path d="M2 21h20M4 21V4l11-2v19m0-13h5v13M8 8h3m-3 4h3m-3 4h3" />
                    </svg>
                    <span>{{ t('CurrentTenant') }}</span>
                    <strong>{{ state.session?.tenant?.tenancyName || t('NotSelected') }}</strong>
                    <el-button link type="primary" @click="tenantDialog = true">
                        {{ t('Change') }}
                    </el-button>
                </div>
                <el-form
                    :key="page"
                    ref="formRef"
                    label-position="top"
                    :model="form"
                    :rules="{ ...rules, password: [requiredRule] }"
                    :validate-on-rule-change="false"
                    @submit.prevent="submit">
                    <template v-if="!isLogin">
                        <el-form-item prop="name" :label="t('PersonName')">
                            <el-input
                                v-model="form.name"
                                autocomplete="name"
                                maxlength="64"
                                :placeholder="t('PersonName')" />
                        </el-form-item>
                        <el-form-item prop="userName" :label="t('UserName')">
                            <el-input v-model="form.userName" autocomplete="username" :placeholder="t('UserName')" />
                        </el-form-item>
                        <el-form-item prop="emailAddress" :label="t('EmailAddress')">
                            <el-input
                                v-model="form.emailAddress"
                                autocomplete="email"
                                inputmode="email"
                                :placeholder="t('EmailAddress')" />
                        </el-form-item>
                    </template>
                    <el-form-item v-else prop="userNameOrEmailAddress" :label="t('AccountIdentifier')">
                        <el-input
                            v-model="form.userNameOrEmailAddress"
                            autocomplete="username"
                            :placeholder="t('UserNameOrEmail')">
                            <template #prefix>
                                <svg class="field-icon" viewBox="0 0 24 24" aria-hidden="true">
                                    <circle cx="12" cy="7.5" r="4.25" />
                                    <path d="M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1" />
                                </svg>
                            </template>
                        </el-input>
                    </el-form-item>
                    <el-form-item prop="password" :label="t('Password')">
                        <el-input
                            v-model="form.password"
                            type="password"
                            :autocomplete="isLogin ? 'current-password' : 'new-password'"
                            show-password
                            :placeholder="t('Password')">
                            <template v-if="isLogin" #prefix>
                                <svg class="field-icon" viewBox="0 0 24 24" aria-hidden="true">
                                    <rect x="4" y="10" width="16" height="11.5" rx="2.5" />
                                    <path d="M7 10V7a5 5 0 0 1 10 0v3m-5 4.5v2.7" />
                                </svg>
                            </template>
                        </el-input>
                    </el-form-item>
                    <el-checkbox v-if="isLogin" v-model="form.rememberMe">{{ t('RememberMe') }}</el-checkbox>
                    <el-button class="login-button" type="primary" native-type="submit" :loading="busy">
                        {{ t(isLogin ? 'LogIn' : 'Register') }}
                        <svg
                            v-if="!busy"
                            viewBox="0 0 24 24"
                            width="20"
                            height="20"
                            fill="none"
                            stroke="currentColor"
                            stroke-width="1.8"
                            stroke-linecap="round"
                            stroke-linejoin="round"
                            aria-hidden="true">
                            <path d="M3 12h17m-7-7 7 7-7 7" />
                        </svg>
                    </el-button>
                </el-form>
                <div v-if="!isLogin || state.session?.tenant" class="login-links">
                    {{ t(isLogin ? 'AccountNoAccount' : 'AccountHaveAccount') }}
                    <router-link :to="isLogin ? '/account/register' : '/account/login'">
                        {{ t(isLogin ? 'Register' : 'AccountReturnLogin') }}
                    </router-link>
                </div>
            </section>
        </main>
        <footer>© {{ new Date().getFullYear() }} CustomerBot</footer>
        <ChangeTenantDialog v-model="tenantDialog" />
    </div>
</template>
<style scoped>
.account-page {
    --inset: clamp(36px, 5vw, 112px);
    --card-width: clamp(370px, 30vw, 490px);
    --nav-height: clamp(78px, 11.5svh, 136px);
    position: relative;
    isolation: isolate;
    display: grid;
    grid-template-rows: var(--nav-height) 1fr calc(var(--nav-height) * 0.74);
    padding-inline: var(--inset);
    min-height: 100svh;
    color: white;
    --el-color-primary: #c8101c;
    --el-color-primary-light-3: #a70d17;
    --el-color-primary-dark-2: #980e17;
    background: #191b1e;
}
.factory {
    position: absolute;
    z-index: -1;
    pointer-events: none;
    inset: 0;
}
.factory img {
    width: 100%;
    height: 100%;
    object-fit: cover;
    object-position: 35% center;
}
.factory::after {
    content: '';
    position: absolute;
    inset: 0;
    background:
        linear-gradient(180deg, #0d1118b8, transparent 26%, transparent 50%, #0d1118df 90%),
        linear-gradient(90deg, #12161b26, transparent 33%, #12161b78);
}
.account-header,
.wordmark,
.product-type,
.language-trigger,
.tenant-line,
.login-links {
    display: flex;
    align-items: center;
}
.account-header {
    justify-content: space-between;
    gap: 12px;
}
.wordmark {
    gap: 12px;
    white-space: nowrap;
}
.wordmark svg {
    height: clamp(38px, 3.1vw, 56px);
    width: auto;
}
.product-name {
    font:
        720 clamp(21px, 1.8vw, 32px)/1.2 Inter,
        var(--app-font-family);
    letter-spacing: -0.035em;
}
.product-type {
    gap: 10px;
    font-size: clamp(14px, 1.1vw, 18px);
    line-height: 1.4;
    padding-inline-start: 20px;
    margin-inline-start: 8px;
    border-inline-start: 1px solid #d8ebff66;
    letter-spacing: 0.02em;
    color: #f1f1f1;
    font-weight: 500;
}
.product-type span + span::before {
    content: '·';
    margin-inline-end: 10px;
    opacity: 0.76;
}
.language-trigger {
    height: 40px;
    padding-inline: 14px;
    border: 1px solid #ffffff66;
    border-radius: 9px;
    background: #10141838;
    cursor: pointer;
    font-size: 14px;
    gap: 9px;
    color: #ffffff;
    transition:
        background-color 0.2s,
        border-color 0.2s;
}
.language-trigger:hover,
.language-trigger[aria-expanded='true'] {
    background: #ffffff20;
    border-color: #ffffffad;
}
.language-trigger:focus-visible {
    outline-color: #ffffff;
}
.language-trigger[aria-disabled='true'] {
    cursor: wait;
}
.language-chevron {
    font-size: 11px;
    color: #ffffff;
}
.language-globe,
.language-check {
    color: var(--app-accent);
}
.language-globe,
.language-flag {
    flex: none;
    inline-size: 20px;
    text-align: center;
}
.language-flag {
    display: block;
    border-radius: 2px;
    box-shadow: 0 0 0 1px #183b641c;
}

.language-trigger[aria-expanded='true'] .language-chevron {
    transform: rotate(180deg);
}
:global(.account-language-popover.el-popper.is-light) {
    overflow: hidden;
    border-color: #dbe5f1;
    border-radius: 12px;
    box-shadow: 0 10px 28px #183b6426;
}
.language-menu {
    min-inline-size: 156px;
    max-inline-size: min(280px, calc(100vw - 24px));
    max-block-size: 50dvh;
    overflow-y: auto;
    padding: 5px;
    border-radius: inherit;
}
.language-menu :deep(.el-dropdown-menu__item) {
    justify-content: space-between;
    gap: 12px;
    min-height: 38px;
    padding: 6px 10px;
    border-radius: 7px;
    color: #354a61;
    line-height: 1.4;
    white-space: normal;
    overflow-wrap: anywhere;
}
.language-menu :deep(.el-dropdown-menu__item[aria-current='true']) {
    background: #edf3fd;
    color: var(--app-accent);
    font-weight: 600;
}
.language-menu :deep(.el-dropdown-menu__item:hover),
.language-menu :deep(.el-dropdown-menu__item:focus) {
    background: #e3edfc;
    color: #164b9e;
}
.language-option-name {
    display: flex;
    align-items: center;
    gap: 8px;
    min-inline-size: 0;
}
.language-menu .language-globe,
.language-menu .language-check {
    margin: 0;
}

.account-shell {
    display: grid;
    grid-template-columns: minmax(0, 1fr) var(--card-width);
    column-gap: 4vw;
    margin-inline-end: 2.2vw;
}
.brand-intro {
    align-self: end;
    padding-bottom: 4svh;
    text-shadow: 0 2px 12px #0005;
}
.brand-intro h2 {
    margin: 0;
    font-size: clamp(32px, min(3.8vw, 6.6svh), 76px);
    font-weight: 650;
    line-height: 1.25;
    letter-spacing: 0.04em;
    text-wrap: balance;
}
.brand-intro:lang(en) h2 {
    font-size: clamp(24px, 3.25vw, 64px);
    letter-spacing: -0.025em;
}
.product-list {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5em 1.6em;
    margin: 1.1em 0 0;
    padding: 0;
    list-style: none;
    font-size: clamp(14px, 1.16vw, 22px);
    color: #f0f1f2;
    line-height: 1.5;
    overflow: hidden;
}
.product-list li {
    position: relative;
}
.product-list li::before {
    content: '';
    position: absolute;
    inset-inline-start: -0.8em;
    top: 0.3em;
    height: 0.9em;
    border-inline-start: 1px solid #ffffff73;
}
.account-card {
    --el-border-radius-base: 6px;
    --el-text-color-regular: #263e5e;
    --el-text-color-placeholder: #8395ad;
    grid-column: 2;
    align-self: center;
    min-width: 0;
    padding: clamp(34px, 4.9svh, 58px) clamp(32px, 3vw, 54px);
    border-radius: 14px;
    color: #1e232a;
    background: white;
    box-shadow: 0 16px 56px #0003;
}
.account-heading {
    margin-bottom: clamp(22px, 3.1svh, 38px);
}
.account-heading h1 {
    font-size: clamp(29px, 2.25vw, 40px);
    font-weight: 680;
    line-height: 1.3;
    letter-spacing: 0.015em;
    margin: 0;
}
.account-heading p {
    margin: 9px 0 0;
    font-size: clamp(14px, 1vw, 16px);
    color: #646d79;
    text-wrap: pretty;
}
.tenant-line {
    padding: 11px 14px;
    background: #f4f5f6;
    border-radius: 8px;
    gap: 8px;
    color: #505964;
    margin-bottom: clamp(18px, 2.6svh, 30px);
    font-size: 13px;
}
.tenant-line svg {
    flex: none;
    color: #68717d;
}
.tenant-line strong {
    font-weight: 550;
    color: #232831;
    overflow-wrap: anywhere;
}
.tenant-line .el-button {
    margin-inline-start: auto;
    font-weight: 550;
    font-size: inherit;
}
.account-card :deep(.el-form-item) {
    margin-bottom: clamp(20px, 2.5svh, 30px);
}
.account-card :deep(.el-form-item__error) {
    padding-top: 3px;
}
.account-card :deep(.el-form-item__label) {
    font-size: 14px;
    color: #323a43;
    font-weight: 550;
    margin-bottom: 9px;
}
.account-card :deep(.el-input__wrapper) {
    min-height: clamp(46px, 5.8svh, 54px);
    padding-inline: 15px;
    --el-input-border-color: #d4d8dd;
    --el-input-hover-border-color: #8c96a4;
}
.account-card :deep(.el-input__inner) {
    font-size: 15px;
}
.account-card :deep(.el-input__wrapper.is-focus) {
    box-shadow:
        0 0 0 1px var(--el-color-primary) inset,
        0 0 0 3px #c8101c16;
}
.field-icon {
    width: 19px;
    height: 19px;
    stroke: #7a848e;
    stroke-width: 1.7;
    stroke-linecap: round;
    fill: none;
}
.account-card :deep(.is-focus .field-icon) {
    stroke: var(--el-color-primary);
}
.account-card .el-checkbox {
    height: 24px;
    color: #54667e;
    font-weight: 400;
}
.account-card :deep(.el-checkbox__inner) {
    width: 16px;
    height: 16px;
    border-radius: 4px;
}
.account-card :deep(.el-checkbox__inner::after) {
    top: 2px;
    left: 5px;
}
.login-button {
    display: flex;
    width: 100%;
    height: clamp(46px, 5.8svh, 54px);
    margin-top: clamp(18px, 3svh, 32px);
    color: white;
    font-size: 16px;
    font-weight: 600;
    border: 0;
    background: var(--el-color-primary);
    transition: filter 0.2s;
}
.login-button svg {
    margin-inline-start: 12px;
}
.login-button:hover:not(.is-loading) {
    filter: brightness(0.92);
}
.login-button:active {
    filter: brightness(0.9);
}
.login-links {
    justify-content: center;
    gap: 6px;
    margin-top: 20px;
    font-size: 14px;
    color: #63738a;
}
.login-links a {
    color: var(--el-color-primary);
    font-weight: 550;
}
footer {
    display: flex;
    justify-content: flex-end;
    align-items: center;
    font-size: 12px;
    letter-spacing: 0.025em;
    color: #d9dce0;
}
.register .account-card {
    padding-block: clamp(24px, 3.3svh, 38px);
}
.register .account-heading,
.register .tenant-line {
    margin-bottom: 18px;
}
.register .account-card :deep(.el-form-item) {
    margin-bottom: 18px;
}
.register .account-card :deep(.el-form-item__label) {
    margin-bottom: 5px;
}
.register .account-card :deep(.el-input__wrapper) {
    min-height: 43px;
}
@media (min-width: 901px) and (max-height: 840px) {
    .account-page.register {
        --nav-height: 68px;
    }
    .register .account-heading p {
        display: none;
    }
    .register .account-card {
        padding-block: 22px;
    }
    .register .login-button,
    .register .login-links {
        margin-top: 14px;
    }
}
@media (max-height: 760px) {
    .account-page {
        --nav-height: 70px;
    }
    .account-card {
        padding-block: 28px;
    }
    .account-heading {
        margin-bottom: 20px;
    }
    .account-card :deep(.el-form-item) {
        margin-bottom: 18px;
    }
    .tenant-line {
        margin-bottom: 16px;
    }
    .login-button {
        margin-top: 16px;
    }
    .login-links {
        margin-top: 14px;
    }
}
@media (max-width: 1150px) {
    .account-page {
        --inset: 4vw;
    }
    .account-shell {
        margin-inline-end: 0;
        column-gap: 3vw;
    }
    .brand-intro h2 {
        font-size: 4vw;
    }
    .product-list {
        max-width: 25em;
    }
}
@media (max-width: 900px) and (orientation: portrait), (max-width: 759px) {
    .account-page {
        --inset: clamp(16px, 5vw, 42px);
        --nav-height: 72px;
        --art-height: clamp(280px, 100svh - 520px, 480px);
        grid-template-rows: var(--nav-height) 1fr auto;
    }
    .factory {
        height: var(--art-height);
    }
    .factory img {
        object-position: 20% center;
    }
    .factory::after {
        background: linear-gradient(#0d1118cc, transparent 36%, #191b1e26 48%, #191b1ef5 84%, #191b1e);
    }
    .account-shell {
        display: flex;
        flex-direction: column;
        align-items: center;
    }
    .brand-intro {
        width: min(100%, 460px);
        min-height: calc(var(--art-height) - var(--nav-height));
        align-self: center;
        display: flex;
        flex-direction: column;
        justify-content: end;
        padding-block: 1em 1.4em;
    }
    .brand-intro h2 {
        font-size: clamp(25px, 5vw, 36px);
    }
    .brand-intro:lang(en) h2 {
        font-size: clamp(20px, 5.2vw, 31px);
    }
    .product-list {
        margin-top: 0.7em;
        font-size: clamp(12px, 3.3vw, 15px);
        gap: 0.25em 1.6em;
    }
    .account-card {
        width: min(100%, 460px);
        padding: 28px clamp(22px, 6vw, 40px);
        border-radius: 12px;
    }
    .account-heading h1 {
        font-size: 27px;
    }
    .account-heading p {
        margin-top: 5px;
    }
    .account-heading,
    .tenant-line {
        margin-bottom: 18px;
    }
    .login-button {
        margin-top: 18px;
    }
    footer {
        padding: 24px 0;
        justify-content: center;
    }
}
@media (max-width: 640px) {
    .account-page {
        --nav-height: 64px;
        --art-height: clamp(258px, 100svh - 548px, 350px);
    }
    .wordmark {
        display: grid;
        grid-template-columns: auto 1fr;
        gap: 1px 8px;
    }
    .wordmark svg {
        height: 36px;
        grid-row: span 2;
    }
    .product-name {
        font-size: 19px;
    }
    .product-type {
        margin: 0;
        padding: 0;
        border: 0;
        gap: 4px;
        font-size: 10px;
        font-weight: 400;
        letter-spacing: 0;
    }
    .product-type span + span::before {
        margin-inline-end: 4px;
    }
    .product-list {
        max-width: 23em;
    }
    .language-trigger {
        padding-inline: 8px;
        font-size: 12px;
        height: 34px;
        gap: 6px;
    }
    .language-trigger svg {
        width: 16px;
    }
    .account-card :deep(.el-input__inner) {
        font-size: 16px;
    }
    .account-card {
        padding-block: 24px;
    }
    .account-card :deep(.el-form-item) {
        margin-bottom: 18px;
    }
    .account-card :deep(.el-input__wrapper),
    .login-button {
        min-height: 46px;
    }
    footer {
        padding-block: 16px;
    }
}
@media (max-width: 410px) {
    .product-type:not(:lang(zh)) span + span {
        display: none;
    }
}
@media (max-height: 720px) and (max-width: 640px) {
    .account-page {
        --art-height: 222px;
        --nav-height: 58px;
    }
    .account-card {
        padding-block: 20px;
    }
    .account-card :deep(.el-input__wrapper) {
        min-height: 43px;
    }
    .tenant-line {
        padding-block: 8px;
    }
}
@media (min-width: 760px) and (max-width: 900px) and (orientation: landscape) {
    .account-page {
        --card-width: 42vw;
    }
    .account-card {
        padding: 24px;
    }
}
</style>
