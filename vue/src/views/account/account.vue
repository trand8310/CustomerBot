<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { state, hasSupplierRole, initialize, setCookie, t } from '../../api';
import { initializeNavigation } from '../../router/navigation';
import { accountApi } from '../../api/account';
import { saveToken } from '../../api/auth';
import { useValidation } from '../../composables/validation';
import { changeLanguage, useLanguageOptions } from '../../composables/language';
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
const changingLanguage = ref(false);
const { languages, currentLanguage } = useLanguageOptions();

async function selectLanguage(name: string) {
    if (changingLanguage.value || name === currentLanguage.value?.name) return;

    changingLanguage.value = true;
    try {
        await changeLanguage(name);
    } catch {
        // The API layer already displays the server error.
    } finally {
        changingLanguage.value = false;
    }
}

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
        saveToken(r, !!form.value.rememberMe);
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
    <div class="account-page">
        <main class="account-shell">
            <section class="brand-stage">
                <div class="brand-wordmark">
                    <i class="fa-solid fa-industry" aria-hidden="true"></i>
                    {{ t('QuotationManagementSystem', '报价管理系统') }}
                </div>
                <div class="brand-intro">
                    <span class="brand-kicker">CUSTOMERBOT / PROCUREMENT</span>
                    <h2>{{ t('QuotationManagementSystem', '报价管理系统') }}</h2>
                    <p>{{ t('AccountWorkflowSlogan', '从需求到生产，让每一次协作更高效') }}</p>
                </div>
                <section class="business-workflow" :aria-label="t('AccountWorkflow', '业务协同流程')">
                    <div class="workflow-header">
                        <span>{{ t('AccountWorkflow', '业务协同流程') }}</span>
                        <span class="workflow-header-caption">CONNECTED WORKFLOW</span>
                    </div>
                    <div class="workflow-nodes">
                        <div class="workflow-track" aria-hidden="true"><span class="workflow-packet"></span></div>
                        <div v-for="(step, index) in [
                            { title: t('AccountWorkflowInquiry', '询价'), code: 'RFQ', icon: 'fa-file-lines', description: t('AccountWorkflowInquiryDescription', '需求发布') },
                            { title: t('AccountWorkflowQuotation', '报价'), code: 'QUOTATION', icon: 'fa-calculator', description: t('AccountWorkflowQuotationDescription', '快速响应') },
                            { title: t('AccountWorkflowPurchase', '采购'), code: 'PURCHASE', icon: 'fa-cart-shopping', description: t('AccountWorkflowPurchaseDescription', '订单协同') },
                            { title: t('AccountWorkflowProduction', '生产'), code: 'PRODUCTION', icon: 'fa-industry', description: t('AccountWorkflowProductionDescription', '制造执行') },
                            { title: t('AccountWorkflowDelivery', '交付'), code: 'DELIVERY', icon: 'fa-truck', description: t('AccountWorkflowDeliveryDescription', '完成闭环') }
                        ]" :key="step.code" class="workflow-node" :style="{ '--step-delay': `${index * 1.6}s` }">
                            <div class="workflow-icon" aria-hidden="true">
                                <i class="fa-solid" :class="step.icon"></i>
                                <span class="workflow-check"><i class="fa-solid fa-check"></i></span>
                            </div>
                            <strong>{{ step.title }}</strong>
                            <small>{{ step.code }}</small>
                            <span class="workflow-description">{{ step.description }}</span>
                        </div>
                    </div>
                    <div class="workflow-progress" aria-hidden="true"><span></span></div>
                    <div class="workflow-benefits">
                        <span><i class="fa-solid fa-bolt" aria-hidden="true"></i>{{ t('AccountWorkflowFastResponse', '快速响应') }}</span>
                        <span><i class="fa-solid fa-link" aria-hidden="true"></i>{{ t('AccountWorkflowEfficientCollaboration', '高效协同') }}</span>
                        <span><i class="fa-solid fa-circle-check" aria-hidden="true"></i>{{ t('AccountWorkflowClosedLoop', '全程闭环') }}</span>
                    </div>
                </section>
                <div class="drawing production-drawing" aria-hidden="true">
                    <svg class="production-scene" viewBox="0 0 640 360" xmlns="http://www.w3.org/2000/svg" focusable="false">
                        <defs>
                            <linearGradient id="cb-steel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e8f1f8"/><stop offset="0.48" stop-color="#91a9bd"/><stop offset="1" stop-color="#526f88"/></linearGradient>
                            <linearGradient id="cb-machine" x1="0" y1="0" x2="1" y2="1"><stop stop-color="#395a79"/><stop offset="1" stop-color="#142b43"/></linearGradient>
                            <linearGradient id="cb-hot" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#fff2bc"/><stop offset="0.45" stop-color="#ffb34c"/><stop offset="1" stop-color="#e75c25"/></linearGradient>
                            <radialGradient id="cb-heat"><stop stop-color="#ffb04b" stop-opacity="0.55"/><stop offset="1" stop-color="#ff7b24" stop-opacity="0"/></radialGradient>
                            <clipPath id="cb-production-track"><rect x="96" y="201" width="487" height="50" rx="3"/></clipPath>
                            <pattern id="cb-floor-grid" width="30" height="22" patternUnits="userSpaceOnUse"><path d="M30 0H0V22" stroke="#8fbcdf" stroke-opacity="0.12" fill="none"/></pattern>
                        </defs>
                        <rect x="20" y="283" width="600" height="55" rx="5" fill="url(#cb-floor-grid)"/>
                        <g stroke="#82b2d8" stroke-opacity="0.19" fill="none">
                            <path d="M35 279V52L320 12L605 52V279M35 52H605M35 93H605M85 52V278M555 52V278M180 52V278M460 52V278M320 12V93"/>
                            <path d="M35 52L180 93L320 52L460 93L605 52M35 279H605"/>
                            <rect x="105" y="104" width="72" height="70" rx="3"/><rect x="475" y="104" width="72" height="70" rx="3"/>
                        </g>
                        <ellipse cx="320" cy="303" rx="278" ry="24" fill="#071727" opacity="0.4"/>
                        <!-- Overhead crane and moving trolley -->
                        <rect x="62" y="66" width="516" height="13" rx="3" fill="#456681" stroke="#87abc8" stroke-opacity="0.55"/>
                        <path d="M62 72H578" stroke="#d3e3f1" stroke-opacity="0.35"/>
                        <g class="production-crane">
                            <rect x="282" y="61" width="42" height="23" rx="4" fill="#d7a24c" stroke="#ffe1a0" stroke-opacity="0.6"/>
                            <circle cx="292" cy="83" r="5" fill="#172c41"/><circle cx="314" cy="83" r="5" fill="#172c41"/>
                            <path d="M303 84V117" stroke="#bcd2e4" stroke-width="2"/>
                            <path d="M303 117V123Q303 131 311 128Q317 126 314 120" fill="none" stroke="#e9bc6d" stroke-width="4" stroke-linecap="round"/>
                        </g>
                        <!-- Heating furnace -->
                        <ellipse class="production-heat" cx="102" cy="214" rx="90" ry="74" fill="url(#cb-heat)"/>
                        <rect x="34" y="141" width="114" height="130" rx="7" fill="url(#cb-machine)" stroke="#7296b4"/>
                        <rect x="44" y="151" width="94" height="15" rx="3" fill="#57758d"/>
                        <path d="M45 174H137M45 181H137" stroke="#97b5cc" stroke-opacity="0.35"/>
                        <rect x="55" y="190" width="72" height="63" rx="5" fill="#081522" stroke="#c88e49" stroke-width="3"/>
                        <rect class="production-furnace" x="61" y="196" width="60" height="51" rx="3" fill="url(#cb-hot)"/>
                        <path d="M75 246Q61 225 80 209Q76 226 93 229Q108 218 102 204Q126 226 109 246Z" fill="#fff2c6" opacity="0.75" class="production-flame"/>
                        <rect x="49" y="270" width="15" height="21" fill="#385570"/><rect x="121" y="270" width="15" height="21" fill="#385570"/>
                        <circle class="production-indicator" cx="126" cy="158" r="3.5" fill="#80e8b4"/>
                        <!-- Steel roller conveyor -->
                        <rect x="102" y="241" width="490" height="24" rx="4" fill="#203b54" stroke="#6d8da7"/>
                        <rect x="102" y="247" width="490" height="4" fill="#b8cedf" opacity="0.35"/>
                        <g v-for="n in 12" :key="'roller-'+n" :transform="`translate(${116 + (n - 1) * 41}, 246)`">
                            <circle r="11" fill="#6d8ca5" stroke="#b4c9da"/>
                            <g class="production-roller"><path d="M-7 0H7M0 -7V7" stroke="#243c52" stroke-width="2" stroke-linecap="round"/><circle r="3" fill="#d3e3ef"/></g>
                        </g>
                        <g fill="#314e68" stroke="#7393ad" stroke-opacity="0.65"><path d="M139 265H153L149 291H143ZM272 265H286L282 291H276ZM405 265H419L415 291H409ZM548 265H562L558 291H552Z"/></g>
                        <g clip-path="url(#cb-production-track)">
                            <g class="production-material">
                                <g v-for="n in 7" :key="'steel-'+n" :transform="`translate(${16 + (n - 1) * 112}, 216)`">
                                    <path d="M0 0L85 0L98 -8L13 -8Z" fill="#c7d9e7" stroke="#e3edf5" stroke-width="0.6"/>
                                    <path d="M0 0H85V7H49V21H85V28H0V21H36V7H0Z" fill="url(#cb-steel)" stroke="#b5ccde" stroke-width="0.8"/>
                                    <path d="M85 0L98 -8V-1L85 7M49 7L62 0V13L49 21M85 21L98 13V20L85 28" fill="#5f809c" stroke="#a1bace" stroke-width="0.6"/>
                                </g>
                            </g>
                        </g>
                        <!-- Automated rolling and cutting station -->
                        <g>
                            <rect x="182" y="141" width="23" height="141" rx="4" fill="url(#cb-machine)" stroke="#83a3bc"/>
                            <rect x="277" y="141" width="23" height="141" rx="4" fill="url(#cb-machine)" stroke="#83a3bc"/>
                            <rect x="177" y="137" width="128" height="27" rx="5" fill="#496983" stroke="#91b0c8"/>
                            <rect x="187" y="144" width="54" height="6" rx="2" fill="#a1bed2" opacity="0.5"/>
                            <circle class="production-indicator" cx="289" cy="150" r="4" fill="#83edb3"/>
                            <g class="production-press">
                                <rect x="228" y="164" width="27" height="25" rx="3" fill="#8ca9be"/>
                                <rect x="237" y="187" width="9" height="19" fill="#d3e3ee"/>
                                <path d="M213 204H270L259 215H224Z" fill="url(#cb-steel)" stroke="#d4e3ee"/>
                            </g>
                            <g class="production-sparks" fill="#ffd18a" stroke="#ffbf61" stroke-width="1.6" stroke-linecap="round">
                                <path d="M241 219L217 199M244 219L268 196M242 220L207 216M246 220L279 215M244 218V193"/>
                                <circle cx="215" cy="191" r="1.8"/><circle cx="276" cy="205" r="2"/><circle cx="253" cy="186" r="1.8"/>
                            </g>
                        </g>
                        <!-- Industrial robotic arm -->
                        <g transform="translate(471 271)">
                            <ellipse cx="0" cy="18" rx="48" ry="9" fill="#081725" opacity="0.45"/>
                            <rect x="-38" y="0" width="76" height="17" rx="4" fill="#405f78" stroke="#82a1b9"/>
                            <rect x="-22" y="-17" width="44" height="20" rx="7" fill="#c98b36" stroke="#f5d497"/>
                            <g transform="translate(0 -18)">
                                <g class="production-arm">
                                    <path d="M-12 0L-46 -69Q-49 -82 -36 -87L-27 -89Q-16 -90 -10 -77L15 -7Z" fill="#d79b45" stroke="#f4d294" stroke-width="1.4"/>
                                    <path d="M-3 -8L-34 -72" stroke="#f8d99f" stroke-width="4" stroke-linecap="round" opacity="0.8"/>
                                    <circle r="15" fill="#b37931" stroke="#f3cd88" stroke-width="2"/><circle r="6" fill="#425b70"/>
                                    <g transform="translate(-31 -79)">
                                        <g class="production-forearm">
                                            <path d="M-4 -11L-74 -32Q-84 -35 -88 -23L-89 -17Q-90 -8 -77 -5L-4 12Z" fill="#e3aa51" stroke="#f5d79e" stroke-width="1.4"/>
                                            <path d="M-15 -4L-74 -22" stroke="#ffdfa0" stroke-width="3" stroke-linecap="round"/>
                                            <circle r="13" fill="#bc853c" stroke="#f3cd88" stroke-width="2"/><circle r="5" fill="#425b70"/>
                                            <g transform="translate(-83 -17)">
                                                <circle r="8" fill="#b0c6d7" stroke="#405b71" stroke-width="3"/>
                                                <path d="M-5 6V19M5 6V19M-5 19L-13 27M5 19L13 27" stroke="#c9dce9" stroke-width="4" stroke-linecap="round" fill="none"/>
                                                <circle class="production-indicator" cy="27" r="2.5" fill="#8be6ff"/>
                                            </g>
                                        </g>
                                    </g>
                                </g>
                            </g>
                        </g>
                        <!-- Finished steel and inspection station -->
                        <g transform="translate(555 182)">
                            <rect x="-14" y="-25" width="28" height="78" rx="4" fill="#28475f" stroke="#86a7c0"/>
                            <rect x="-24" y="-28" width="48" height="20" rx="4" fill="#42647f" stroke="#8badc7"/>
                            <rect x="-18" y="-23" width="36" height="9" rx="2" fill="#0f2539"/>
                            <circle class="production-indicator" cx="12" cy="-18" r="2.5" fill="#81eab0"/>
                            <path class="production-scan" d="M0 -8L-27 51H27Z" fill="#77e4ff" opacity="0.18"/>
                        </g>
                        <g class="production-flow" stroke="#91c7ed" stroke-width="1.6" fill="none" stroke-linecap="round" stroke-linejoin="round">
                            <path d="M153 315H215M208 309L215 315L208 321"/><path d="M289 315H351M344 309L351 315L344 321"/><path d="M425 315H487M480 309L487 315L480 321"/>
                        </g>
                    </svg>
                </div>
                <div class="brand-footer"><span class="brand-status"></span> CUSTOMERBOT <span class="brand-divider">/</span> INDUSTRIAL PROCUREMENT</div>
            </section>
            <section class="form-stage">
                <div class="account-card">
                    <div class="account-emblem" aria-hidden="true"><i class="fa-solid fa-shield-halved"></i></div>
                    <div class="account-heading">
                        <h1>{{ page === 'login' ? t('LogIn', '登录') : t('Register', '注册') }}</h1>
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
                                <img
                                    v-if="currentLanguage?.flag"
                                    :src="currentLanguage.flag"
                                    class="language-flag"
                                    alt="" />
                                <i v-else class="fa-solid fa-globe language-globe" aria-hidden="true"></i>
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
                                            <img
                                                v-if="language.flag"
                                                :src="language.flag"
                                                class="language-flag"
                                                alt="" />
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
                                <el-input v-model="form.name" maxlength="64" :placeholder="t('PersonName', '名称')" />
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
                                :placeholder="t('UserNameOrEmail', '用户名或邮箱')">
                                <template #prefix><i class="fa-regular fa-user" aria-hidden="true"></i></template>
                            </el-input>
                        </el-form-item>
                        <el-form-item prop="password" :label="t('Password', '密码')">
                            <el-input
                                v-model="form.password"
                                type="password"
                                :autocomplete="page === 'login' ? 'current-password' : 'new-password'"
                                show-password
                                :placeholder="t('Password', '密码')">
                                <template #prefix><i class="fa-solid fa-lock" aria-hidden="true"></i></template>
                            </el-input>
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
.account-card {
    width: 100%;
    max-width: 380px;
}
.account-heading {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 12px;
    margin-bottom: 25px;
}
.account-heading h1 {
    margin: 0;
    min-width: 0;
    overflow-wrap: anywhere;
    font-size: clamp(28px, 2.4vw, 38px);
    font-weight: 650;
    line-height: 1.2;
    color: var(--app-text);
}
.language-trigger {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    min-height: 40px;
    padding: 0 11px;
    border: 1px solid #dbe5f1;
    border-radius: 999px;
    background: #f5f8fc;
    color: #354a61;
    font: 600 13px/1 var(--app-font-family);
    cursor: pointer;
    -webkit-tap-highlight-color: transparent;
}
.language-trigger:hover,
.language-trigger[aria-expanded='true'] {
    border-color: #b6cef1;
    background: #edf3fd;
}
.language-trigger:focus-visible {
    outline: 2px solid var(--app-accent);
    outline-offset: 2px;
}
.language-trigger[aria-disabled='true'] {
    cursor: wait;
}
.language-name {
    max-inline-size: min(14ch, 24vw);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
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
.language-chevron {
    color: #526579;
    font-size: 10px;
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
}
/* Modern industrial enterprise theme */
.account-shell {
    grid-template-columns: minmax(0, 1.12fr) minmax(0, 1fr);
    background: #f4f7fb;
}
.brand-stage {
    display: flex;
    flex-direction: column;
    min-width: 0;
    background-color: #10243d;
    background-image: linear-gradient(90deg, #a3c6e80c 1px, transparent 1px), linear-gradient(#a3c6e80c 1px, transparent 1px), radial-gradient(ellipse at 75% 65%, #315c85, transparent 60%), linear-gradient(145deg, #0b1b2e, #17395a);
    background-size: 40px 40px, 40px 40px, 100% 100%, 100% 100%;
}
.brand-wordmark {
    padding: 42px clamp(32px, 5vw, 78px);
    font-size: 20px;
    letter-spacing: 0.02em;
}
.brand-wordmark i {
    display: grid;
    place-items: center;
    width: 44px;
    height: 44px;
    flex-shrink: 0;
    border: 1px solid #ffffff30;
    border-radius: 12px;
    background: #ffffff12;
    color: #d7e9ff;
}
.brand-intro {
    position: relative;
    z-index: 2;
    margin: clamp(24px, 6vh, 85px) clamp(32px, 5vw, 78px) 0;
}
.brand-kicker {
    font-size: 11px;
    letter-spacing: 0.19em;
    color: #a7c8e8;
    font-weight: 600;
}
.brand-intro h2 {
    margin: 18px 0;
    font-size: clamp(30px, 3.8vw, 58px);
    font-weight: 650;
    line-height: 1.25;
    letter-spacing: 0.02em;
}
.brand-intro p {
    margin: 0;
    color: #a9c0d6;
    font-size: clamp(10px, 1vw, 13px);
    letter-spacing: 0.12em;
    line-height: 1.8;
}
.drawing {
    position: relative;
    inset: auto;
    flex: 1;
    min-height: 280px;
    margin: 20px 0;
    perspective: 1100px;
}
.drawing::before {
    content: '';
    position: absolute;
    width: 76%;
    height: 74%;
    border: 1px solid #c2ddfa20;
    background: radial-gradient(ellipse, #81b0dd16, transparent 65%);
    border-radius: 50%;
}
.beam {
    --width: clamp(120px, 30cqw, 250px);
    --length: calc(var(--width) * 1.6);
    transform: rotateX(-22deg) rotateY(-38deg);
    animation: account-beam-float 9s ease-in-out infinite;
    will-change: transform;
}
.front { background: linear-gradient(110deg, #edf3f8, #8da5ba 48%, #c6d6e3); }
.face-top { background: linear-gradient(100deg, #b5c9da, #eff5fa 45%, #91a9bc); }
.face-side { background: linear-gradient(110deg, #465e74, #8ea9c0); }
.brand-footer {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 10px;
    padding: 24px clamp(32px, 5vw, 78px) 36px;
    color: #9fb7cc;
    font-size: 10px;
    letter-spacing: 0.12em;
}
.brand-status { width: 7px; height: 7px; border-radius: 50%; background: #7dd3b5; }
.brand-divider { opacity: 0.5; }
.form-stage {
    padding: 92px clamp(28px, 5vw, 80px) 64px;
    background: radial-gradient(ellipse at top right, #e7eff9, transparent 65%), #f5f7fa;
}
.account-card {
    max-width: 440px;
    padding: clamp(26px, 3.2vw, 44px);
    background: #fff;
    border: 1px solid #e0e7f0;
    border-radius: 18px;
    box-shadow: 0 24px 70px #183b6410, 0 3px 12px #183b6408;
}
.account-emblem {
    display: grid;
    place-items: center;
    width: 48px;
    height: 48px;
    margin-bottom: 20px;
    border-radius: 12px;
    background: #edf3fc;
    color: #245dc1;
    font-size: 21px;
}
.account-heading h1 { color: #142b43; font-size: 32px; letter-spacing: -0.02em; }
.tenant-line {
    min-height: 46px;
    padding: 10px 13px;
    margin-bottom: 24px;
    background: #f3f6fb;
    border: 1px solid #e1e8f2;
    border-radius: 8px;
    color: #526579;
}
.account-card :deep(.el-form-item) { margin-bottom: 23px; }
.account-card :deep(.el-form-item__label) { color: #354a61; font-weight: 600; }
.account-card :deep(.el-input__wrapper) {
    min-height: 50px;
    border-radius: 8px;
    padding-inline: 14px;
    box-shadow: 0 0 0 1px #d5deea inset;
    transition: box-shadow 160ms ease;
}
.account-card :deep(.el-input__wrapper.is-focus) { box-shadow: 0 0 0 1px #245dc1 inset, 0 0 0 3px #245dc112; }
.account-card :deep(.el-form-item.is-error .el-input__wrapper) { box-shadow: 0 0 0 1px var(--el-color-danger) inset; }
.account-card :deep(.el-input__prefix-inner) { color: #8496aa; }
.login-button {
    height: 50px;
    margin-top: 16px;
    border-radius: 8px;
    border-color: #245dc1;
    background: #245dc1;
    font-size: 15px;
    box-shadow: 0 5px 14px #245dc126;
}
.login-button:hover:not(.is-disabled) { background: #194fae; border-color: #194fae; }
.login-links {
    margin-top: 23px;
}

/* Connected RFQ-to-delivery business workflow */
.brand-intro { margin-top: clamp(4px, 2vh, 24px); }
.brand-intro h2 { margin: 12px 0; }
.brand-intro p { font-size: clamp(12px, 1.1vw, 16px); letter-spacing: 0.05em; }
.business-workflow {
    position: relative;
    z-index: 2;
    margin: 30px clamp(20px, 3.5vw, 58px) 0;
    padding: clamp(14px, 1.8vw, 26px);
    border: 1px solid #8abce52b;
    border-radius: 16px;
    background: linear-gradient(145deg, #294d715c, #112b465c);
    box-shadow: 0 14px 40px #06132129;
    animation: account-enter 850ms 250ms ease-out both;
}
.workflow-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    flex-wrap: wrap;
    gap: 8px;
    color: #e3efff;
    font-size: 14px;
    font-weight: 600;
    margin-bottom: 26px;
}
.workflow-header-caption { font-size: 9px; font-weight: 500; letter-spacing: 0.12em; color: #96b6d3; }
.workflow-nodes {
    --node-size: clamp(32px, 3.6vw, 54px);
    display: grid;
    grid-template-columns: repeat(5, minmax(0, 1fr));
    position: relative;
    direction: ltr;
}
.workflow-track {
    position: absolute;
    top: calc(var(--node-size) / 2);
    left: 10%;
    right: 10%;
    height: 2px;
    background: #668eb365;
    border-radius: 2px;
}
.workflow-packet {
    position: absolute;
    top: 50%;
    left: 0;
    width: 9px;
    height: 9px;
    border-radius: 50%;
    background: #e3faff;
    box-shadow: 0 0 8px #7de6ff, 0 0 18px 5px #5fd7ff65;
    animation: workflow-data-travel 8s linear infinite;
}
.workflow-node {
    position: relative;
    min-width: 0;
    display: flex;
    flex-direction: column;
    align-items: center;
    text-align: center;
    gap: 5px;
    padding: 0 2px;
}
.workflow-icon {
    position: relative;
    display: grid;
    place-items: center;
    width: var(--node-size);
    height: var(--node-size);
    border: 1px solid #6992b6;
    border-radius: 13px;
    color: #c3dbf2;
    background: #203e5d;
    font-size: clamp(14px, 1.6vw, 22px);
    margin-bottom: 7px;
    animation: workflow-node-active 8s var(--step-delay) ease-in-out infinite;
}
.workflow-check {
    position: absolute;
    top: -5px;
    right: -5px;
    width: 17px;
    height: 17px;
    display: grid;
    place-items: center;
    border-radius: 50%;
    border: 2px solid #17334f;
    color: #12382b;
    background: #8cebc0;
    font-size: 8px;
    opacity: 0;
    animation: workflow-check-active 8s var(--step-delay) ease-in-out infinite;
}
.workflow-node strong { color: #f0f7ff; font-size: clamp(12px, 1.3vw, 18px); font-weight: 600; overflow-wrap: anywhere; }
.workflow-node small { color: #90b4d3; font-size: clamp(7px, 0.7vw, 10px); letter-spacing: 0.02em; overflow-wrap: anywhere; }
.workflow-description { color: #a9c1d6; font-size: clamp(10px, 0.85vw, 13px); line-height: 1.5; overflow-wrap: anywhere; }
.workflow-progress { position: relative; height: 3px; overflow: hidden; border-radius: 4px; background: #a3c6e820; margin-top: 25px; }
.workflow-progress > span { display: block; width: 100%; height: 100%; transform-origin: left center; background: linear-gradient(90deg, #5b9fe8, #86ecc7); animation: workflow-progress-run 8s linear infinite; }
.workflow-benefits { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 10px; margin-top: 17px; color: #b9d0e7; font-size: clamp(10px, 0.9vw, 13px); }
.workflow-benefits span { display: inline-flex; align-items: center; gap: 6px; }
.workflow-benefits i { color: #86d7c4; }
@keyframes workflow-data-travel {
    0% { left: 0; transform: translate(-50%, -50%); opacity: 0; }
    3% { opacity: 1; }
    80% { left: 100%; transform: translate(-50%, -50%); opacity: 1; }
    90%, 100% { left: 100%; transform: translate(-50%, -50%); opacity: 0; }
}
@keyframes workflow-node-active {
    0%, 20% { border-color: #90e4ff; color: #ffffff; background: #32739e; box-shadow: 0 0 0 4px #77d8ff18, 0 0 18px #77d8ff55; transform: translateY(-3px); }
    30%, 100% { border-color: #6992b6; color: #c3dbf2; background: #203e5d; box-shadow: none; transform: translateY(0); }
}
@keyframes workflow-check-active {
    0%, 5% { opacity: 0; transform: scale(0.6); }
    12%, 72% { opacity: 1; transform: scale(1); }
    95%, 100% { opacity: 0; transform: scale(0.6); }
}
@keyframes workflow-progress-run {
    0% { transform: scaleX(0); }
    80%, 92% { transform: scaleX(1); opacity: 1; }
    100% { transform: scaleX(1); opacity: 0; }
}
@media (min-width: 761px) and (max-height: 850px) {
    .brand-wordmark { padding-block: 24px; }
    .business-workflow { margin-top: 20px; }
    .workflow-header { margin-bottom: 18px; }
    .workflow-progress { margin-top: 16px; }
    .brand-footer { padding-block: 14px; }
}
@media (max-width: 760px) {
    .business-workflow { margin: 0 18px 18px; padding: 15px 10px; }
    .workflow-nodes { --node-size: 36px; }
    .workflow-description { display: none; }
    .workflow-progress { margin-top: 15px; }
    .workflow-benefits { justify-content: center; }
}
@media (prefers-reduced-motion: reduce) {
    .business-workflow, .workflow-packet, .workflow-icon, .workflow-check, .workflow-progress > span { animation: none; }
    .workflow-packet { display: none; }
    .workflow-check { opacity: 1; }
}

/* Animated steel manufacturing line */
.production-drawing {
    min-width: 0;
    min-height: 160px;
    padding: 0 clamp(12px, 2.5vw, 40px);
    margin-block: 8px;
    isolation: isolate;
}
.production-drawing::before {
    width: 88%;
    height: 82%;
    z-index: -1;
    border: 0;
}
.production-scene {
    display: block;
    width: 100%;
    max-width: 760px;
    max-height: clamp(180px, 32vh, 340px);
    height: auto;
    overflow: visible;
    filter: drop-shadow(0 18px 26px #05132455);
    animation: production-reveal 1.1s 200ms ease-out both;
}
@keyframes production-reveal {
    from { opacity: 0; transform: translateY(14px); }
    to { opacity: 1; transform: translateY(0); }
}
@keyframes production-conveyor {
    from { transform: translateX(0); }
    to { transform: translateX(112px); }
}
@keyframes production-roller-spin {
    to { transform: rotate(360deg); }
}
@keyframes production-crane-travel {
    0%, 100% { transform: translateX(-85px); }
    50% { transform: translateX(110px); }
}
@keyframes production-arm-work {
    0%, 100% { transform: rotate(-8deg); }
    24%, 38% { transform: rotate(13deg); }
    65%, 80% { transform: rotate(-18deg); }
}
@keyframes production-forearm-work {
    0%, 100% { transform: rotate(5deg); }
    24%, 38% { transform: rotate(-24deg); }
    65%, 80% { transform: rotate(22deg); }
}
@keyframes production-press-work {
    0%, 25%, 65%, 100% { transform: translateY(-8px); }
    40%, 50% { transform: translateY(6px); }
}
@keyframes production-spark-flash {
    0%, 37%, 53%, 100% { opacity: 0; transform: scale(0.65); }
    42%, 48% { opacity: 1; transform: scale(1); }
    45% { opacity: 0.55; transform: scale(1.15); }
}
@keyframes production-heat-breathe {
    0%, 100% { opacity: 0.55; }
    50% { opacity: 1; }
}
@keyframes production-flame-flicker {
    0%, 100% { opacity: 0.55; transform: scaleY(0.85); }
    50% { opacity: 0.95; transform: scaleY(1.05); }
}
@keyframes production-scan-pass {
    0%, 100% { opacity: 0.08; transform: scaleX(0.75); }
    50% { opacity: 0.35; transform: scaleX(1.15); }
}
@keyframes production-flow-pulse {
    0%, 100% { opacity: 0.3; }
    50% { opacity: 0.95; }
}
.production-material { animation: production-conveyor 4s linear infinite; }
.production-roller { transform-origin: 0 0; animation: production-roller-spin 2.47s linear infinite; }
.production-crane { animation: production-crane-travel 12s ease-in-out infinite; }
.production-arm { transform-origin: 0 0; animation: production-arm-work 8s ease-in-out infinite; }
.production-forearm { transform-origin: 0 0; animation: production-forearm-work 8s ease-in-out infinite; }
.production-press { animation: production-press-work 4s ease-in-out infinite; }
.production-sparks { opacity: 0; transform-origin: 243px 219px; animation: production-spark-flash 4s ease-in-out infinite; }
.production-heat, .production-furnace { animation: production-heat-breathe 3s ease-in-out infinite; }
.production-flame { transform-box: fill-box; transform-origin: center bottom; animation: production-flame-flicker 1.8s ease-in-out infinite; }
.production-indicator { animation: production-flow-pulse 2.4s ease-in-out infinite; }
.production-scan { transform-origin: 0 -8px; animation: production-scan-pass 3s ease-in-out infinite; }
.production-flow { animation: production-flow-pulse 3s ease-in-out infinite; }
@media (prefers-reduced-motion: reduce) {
    .production-scene, .production-scene * { animation: none !important; }
}

/* Industrial motion effects */
@keyframes account-enter {
    from { opacity: 0; transform: translateY(22px); }
    to { opacity: 1; transform: translateY(0); }
}
@keyframes account-card-enter {
    from { opacity: 0; transform: translateY(24px) scale(0.98); }
    to { opacity: 1; transform: translateY(0) scale(1); }
}
@keyframes account-beam-float {
    0%, 100% { transform: translateY(0) rotateX(-22deg) rotateY(-38deg); }
    50% { transform: translateY(-16px) rotateX(-16deg) rotateY(-24deg); }
}
@keyframes account-halo-breathe {
    0%, 100% { opacity: 0.45; transform: scale(0.96); }
    50% { opacity: 0.85; transform: scale(1.04); }
}
@keyframes account-light-sweep {
    0%, 15% { transform: translateX(-145%) skewX(-18deg); opacity: 0; }
    28% { opacity: 0.65; }
    55%, 100% { transform: translateX(145%) skewX(-18deg); opacity: 0; }
}
@keyframes account-status-pulse {
    0%, 100% { opacity: 1; transform: scale(1); }
    50% { opacity: 0.6; transform: scale(0.8); }
}
.brand-stage::after {
    content: '';
    position: absolute;
    inset: -15%;
    z-index: -1;
    pointer-events: none;
    background: linear-gradient(90deg, transparent 30%, #8ac9ff12 50%, transparent 70%);
    animation: account-light-sweep 14s ease-in-out infinite;
}
.brand-wordmark {
    animation: account-enter 650ms cubic-bezier(0.22, 1, 0.36, 1) both;
}
.brand-intro {
    animation: account-enter 850ms 150ms cubic-bezier(0.22, 1, 0.36, 1) both;
}
.brand-footer {
    animation: account-enter 750ms 300ms ease-out both;
}
.drawing::before {
    animation: account-halo-breathe 6s ease-in-out infinite;
}
.brand-status {
    box-shadow: 0 0 10px #7dd3b570;
    animation: account-status-pulse 3s ease-in-out infinite;
}
.account-card {
    animation: account-card-enter 750ms 120ms cubic-bezier(0.22, 1, 0.36, 1) both;
}
.account-emblem {
    transition: transform 220ms ease, background-color 220ms ease;
}
.account-card:focus-within .account-emblem {
    transform: translateY(-2px);
    background-color: #dfeaff;
}
.account-card :deep(.el-input__wrapper) {
    transition: box-shadow 180ms ease, background-color 180ms ease;
}
.account-card :deep(.el-input__wrapper:hover) {
    background-color: #fafcff;
}
.login-button {
    transition: transform 180ms ease, box-shadow 180ms ease, background-color 180ms ease, border-color 180ms ease;
}
@media (hover: hover) and (pointer: fine) {
    .login-button:hover:not(.is-disabled):not(.is-loading) {
        transform: translateY(-2px);
        box-shadow: 0 9px 22px #245dc138;
    }
}
.login-button:active:not(.is-disabled):not(.is-loading) {
    transform: translateY(1px) scale(0.99);
    box-shadow: 0 2px 6px #245dc126;
}
@media (prefers-reduced-motion: reduce) {
    .brand-stage::after,
    .brand-wordmark,
    .brand-intro,
    .brand-footer,
    .drawing::before,
    .beam,
    .brand-status,
    .account-card {
        animation: none;
        will-change: auto;
    }
    .account-emblem,
    .account-card :deep(.el-input__wrapper),
    .login-button {
        transition: none;
    }
    .account-card:focus-within .account-emblem,
    .login-button:hover:not(.is-disabled):not(.is-loading),
    .login-button:active:not(.is-disabled):not(.is-loading) {
        transform: none;
    }
}
@media (max-width: 760px) {
    .account-shell { grid-template-columns: 1fr; grid-template-rows: auto 1fr; }
    .brand-wordmark { padding: 18px 24px; font-size: 18px; }
    .brand-wordmark i { width: 36px; height: 36px; }
    .brand-intro, .brand-footer, .drawing { display: none; }
    .form-stage { padding: 78px 18px 32px; align-items: start; }
    .account-card { max-width: 440px; padding: 26px; border-radius: 14px; }
    .account-heading h1 { font-size: 28px; }
}
/* Carry the backdrop across both desktop columns. Only the grid texture fades at the seam. */
@media (min-width: 761px) {
    .account-shell {
        --backdrop-direction: 90deg;
        background:
            radial-gradient(ellipse at 28% 90%, #40689070, transparent 48%),
            linear-gradient(var(--backdrop-direction), #101f32 0%, #192f48 35%, #344e68 46%, #657e96 54%, #a7b9c9 62%, #dce5ed 72%, #eff3f8 84%, #f5f7fa 100%);
    }
    .account-shell:dir(rtl) { --backdrop-direction: 270deg; }
    .brand-stage, .form-stage { background: transparent; }
    .brand-stage::before {
        content: '';
        position: absolute;
        inset: 0;
        z-index: -1;
        pointer-events: none;
        background-image: linear-gradient(90deg, #a3c6e80c 1px, transparent 1px), linear-gradient(#a3c6e80c 1px, transparent 1px);
        background-size: 40px 40px;
        mask-image: linear-gradient(var(--backdrop-direction), black 65%, transparent);
    }
    .brand-stage::after {
        /* The moving highlight would otherwise be clipped at the column edge. */
        display: none;
    }
}
/* Viewport-fit account layout: keep the whole page within the visible screen. */
.account-page {
    position: fixed;
    inset: 0;
    width: 100%;
    height: 100%;
    height: 100dvh;
    overflow: hidden;
    box-sizing: border-box;
}
.account-shell {
    width: 100%;
    height: 100%;
    min-height: 0;
    min-width: 0;
    grid-template-rows: minmax(0, 1fr);
    overflow: hidden;
    box-sizing: border-box;
}
.brand-stage, .form-stage {
    min-width: 0;
    min-height: 0;
    box-sizing: border-box;
}
.brand-wordmark, .brand-intro, .business-workflow, .brand-footer {
    flex-shrink: 0;
}
.brand-wordmark { padding-block: clamp(16px, 3.5dvh, 42px); }
.brand-intro { margin-top: clamp(0px, 1.5dvh, 24px); }
.brand-intro h2 { font-size: clamp(24px, min(3.8vw, 6.5dvh), 58px); }
.business-workflow {
    margin-top: clamp(10px, 2.5dvh, 30px);
    padding-block: clamp(10px, 2dvh, 26px);
}
.workflow-header { margin-bottom: clamp(10px, 2.5dvh, 26px); }
.workflow-nodes { --node-size: clamp(30px, min(3.6vw, 5.8dvh), 54px); }
.workflow-progress { margin-top: clamp(10px, 2.5dvh, 25px); }
.workflow-benefits { margin-top: clamp(8px, 1.6dvh, 17px); }
.production-drawing {
    flex: 1 1 0;
    min-height: 0;
    grid-template-rows: minmax(0, 1fr);
    overflow: hidden;
    margin-block: 4px;
}
.production-scene {
    width: 100%;
    height: 100%;
    min-height: 0;
    max-height: 340px;
    object-fit: contain;
}
.brand-footer { padding-block: clamp(10px, 2dvh, 24px); }
.form-stage {
    grid-template-rows: minmax(min-content, 1fr);
    align-items: safe center;
    padding-block: clamp(16px, 4dvh, 48px);
    overflow-x: hidden;
    overflow-y: auto;
    scrollbar-width: none;
    overscroll-behavior: contain;
}
.form-stage::-webkit-scrollbar { display: none; }
.account-card { min-width: 0; box-sizing: border-box; }
@media (max-height: 850px) {
    .account-card { padding-block: clamp(18px, 3dvh, 32px); }
    .account-emblem { width: 40px; height: 40px; margin-bottom: 12px; }
    .account-heading { margin-bottom: 18px; }
    .account-heading h1 { font-size: 28px; }
    .tenant-line { min-height: 36px; padding-block: 6px; margin-bottom: 16px; }
    .account-card :deep(.el-form-item) { margin-bottom: 18px; }
    .account-card :deep(.el-input__wrapper) { min-height: 44px; }
    .login-button { height: 44px; margin-top: 10px; }
    .login-links { margin-top: 14px; }
}
@media (min-width: 761px) and (max-height: 620px) {
    .brand-wordmark { padding-block: 12px; }
    .brand-wordmark i { width: 34px; height: 34px; }
    .brand-intro h2 { margin-block: 6px; }
    .workflow-description, .workflow-header-caption { display: none; }
    .workflow-node { gap: 3px; }
    .workflow-icon { margin-bottom: 3px; }
    .brand-footer { padding-block: 8px; }
    .form-stage { padding-block: 12px; }
    .account-card { padding-block: 16px; }
    .account-emblem { display: none; }
    .account-heading { margin-bottom: 12px; }
    .tenant-line { margin-bottom: 12px; }
    .account-card :deep(.el-form-item) { margin-bottom: 16px; }
}
@media (max-width: 760px) {
    .account-shell { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto minmax(0, 1fr); }
    .brand-wordmark { padding: 12px 18px; }
    .business-workflow { margin: 0 12px 12px; padding: 10px 8px; }
    .workflow-header { margin-bottom: 10px; }
    .workflow-nodes { --node-size: 32px; }
    .workflow-icon { margin-bottom: 2px; }
    .workflow-progress { margin-top: 10px; }
    .workflow-benefits { margin-top: 8px; gap: 8px; }
    .form-stage { padding: 16px; }
    .account-card { padding: clamp(16px, 3dvh, 26px); }
}
@media (max-width: 760px) and (max-height: 720px) {
    .workflow-benefits, .workflow-header-caption, .workflow-node small { display: none; }
    .account-emblem { display: none; }
    .account-heading { margin-bottom: 12px; }
    .business-workflow { margin-bottom: 8px; }
}
@media (max-height: 480px) {
    .production-drawing, .brand-footer { display: none; }
}
@media (max-width: 760px) and (max-height: 560px) {
    .business-workflow { display: none; }
}
</style>
