<script setup lang="ts">
import { ref, computed, onMounted } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { hasSupplierRole, initialize, state } from './api';
import { initializeNavigation } from './router/navigation';
import { startNotifications } from './services/notifications';
import en from 'element-plus/es/locale/lang/en';
import zhCn from 'element-plus/es/locale/lang/zh-cn';
import fr from 'element-plus/es/locale/lang/fr';
import es from 'element-plus/es/locale/lang/es';
import ja from 'element-plus/es/locale/lang/ja';
import it from 'element-plus/es/locale/lang/it';
import nl from 'element-plus/es/locale/lang/nl';
import lt from 'element-plus/es/locale/lang/lt';
import tr from 'element-plus/es/locale/lang/tr';
import fa from 'element-plus/es/locale/lang/fa';
import ptBr from 'element-plus/es/locale/lang/pt-br';
const locales: Record<string, any> = { en, zh: zhCn, fr, es, ja, it, nl, lt, tr, fa, pt: ptBr };

const loading = ref(true),
    route = useRoute(),
    router = useRouter();

const elementLocale = computed(
    () => locales[(state.config?.localization?.currentLanguage?.name || 'en').split('-')[0].toLowerCase()] || en
);

async function boot() {
    loading.value = true;
    try {
        if (route.name === 'supplier-activation') return;
        await initialize();
        await initializeNavigation(hasSupplierRole());
        // The first match may be the fallback before the server-provided routes are registered.
        await router.replace({ path: route.path, query: route.query, hash: route.hash, force: true });
        if (state.session?.user) startNotifications();
    } catch {
        state.config = null;
    } finally {
        loading.value = false;
    }
}

onMounted(boot);
</script>
<template>
    <el-config-provider :locale="elementLocale">
        <div v-loading="loading" element-loading-text="正在连接服务器...">
            <div
                v-if="!loading && !state.config && route.name !== 'login' && route.name !== 'supplier-activation'"
                class="login-wrap">
                <div class="panel">
                    无法加载应用，请检查后端连接或菜单配置。
                    <el-button @click="boot">重试</el-button>
                </div>
            </div>
            <router-view v-else-if="!loading" />
        </div>
    </el-config-provider>
</template>
<style>
:root {
    --card-header-height: 56px;
    --app-text: #16283a;
    --app-muted: #526579;
    --app-surface: #fff;
    --app-canvas: #f3f6fa;
    --app-border: #dee6ed;
    --app-accent: #245dc1;
    --el-color-primary: var(--app-accent);
    --el-color-primary-light-3: #477ad0;
    --el-color-primary-light-5: #7da2df;
    --el-color-primary-light-7: #b6cef1;
    --el-color-primary-light-8: #d3e2f6;
    --el-color-primary-light-9: #edf3fd;
    --el-color-primary-dark-2: #164b9e;
    --el-border-radius-base: 5px;
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
    --el-font-family: var(--app-font-family);
    --el-font-size-base: 0.8125rem;
    --el-font-size-small: 0.75rem;
    --el-font-size-extra-small: 0.75rem;
}
:root:lang(zh) {
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
}
:root:lang(zh-Hant),
:root:lang(zh-TW) {
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Source Han Sans TC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
}
:root:lang(zh-HK) {
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "PingFang HK", "Microsoft JhengHei", "Noto Sans CJK HK", "Noto Sans CJK TC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
}
:root:lang(ja) {
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Yu Gothic UI", "Meiryo", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP", "Source Han Sans JP", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
}
:root:lang(ko) {
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Source Han Sans K", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
}
:root:lang(fa),
:root:lang(ar) {
    --app-font-family: Tahoma, "Noto Sans Arabic", "Segoe UI", "Inter", Arial, "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", sans-serif;
}
*,
*::before,
*::after {
    box-sizing: border-box;
}
body,
button,
input,
select,
textarea,
.el-message-box,
.el-dialog,
.el-popper {
    font-family: var(--app-font-family);
}
body {
    margin: 0;
    color: var(--app-text);
    background: var(--app-canvas);
    font-size: 14px;
    line-height: 1.5;
    font-variant-numeric: lining-nums tabular-nums;
}
a {
    color: var(--app-accent);
    text-decoration: none;
}
a:hover {
    text-decoration: underline;
}
button:focus-visible,
a:focus-visible {
    outline: 2px solid #245dc1;
    outline-offset: 3px;
}
h1,
h2,
h3 {
    line-height: 1.25;
}
.heading {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 1rem;
    margin-bottom: 18px;
}
.heading h1 {
    margin: 0;
    font-size: 23px;
    font-weight: 650;
}
.panel {
    padding: clamp(14px, 2vw, 22px);
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: 6px;
    box-shadow: 0 2px 6px #16304a08;
}
.card-heading {
    display: flex;
    align-items: center;
    min-height: var(--card-header-height);
    box-sizing: border-box;
}
.panel:has(> .card-heading) {
    padding-block-start: 0;
}
.app-content .vxe-table {
    --vxe-ui-table-cell-padding-small: 9px;
    --vxe-ui-font-family: var(--app-font-family);
    --vxe-ui-font-color: var(--app-text);
    --vxe-ui-font-primary-color: var(--app-accent);
    --vxe-ui-table-header-background-color: #edf2f8;
    --vxe-ui-table-row-hover-background-color: #f0f5ff;
    --vxe-ui-table-row-current-background-color: #dceaff;
    --vxe-ui-table-row-hover-current-background-color: #d2e4ff;
    --vxe-ui-table-border-color: var(--app-border);
}
.app-content .vxe-table :is(.vxe-body--column, .vxe-header--column) > .vxe-cell {
    padding-inline: clamp(12px, 1.2vw, 18px);
}
.app-content .vxe-table .row-gutter {
    position: relative;
    font-variant-numeric: tabular-nums;
    color: var(--app-muted);
}
.app-content .vxe-body--row:not(.row--current):not(.row--hover) > .row-gutter {
    background-color: #f5f7fa;
}
.app-content .vxe-table .row-gutter > .vxe-cell {
    padding-inline: 7px 3px;
}
.app-content .row--current > .row-gutter::before {
    content: '';
    position: absolute;
    inset-inline-start: 2px;
    top: 50%;
    transform: translateY(-50%);
    border-block: 4px solid transparent;
    border-inline-start: 5px solid var(--app-accent);
}
:root {
    --md-primary: #235ba6;
    --md-on-surface: #19212c;
    --md-surface: #fff;
    --md-container: #edf2fa;
    --md-outline: #768292;
    --md-outline-variant: #c4cbd6;
}
:is(.business-form, .el-dialog .el-form, .app-content .el-form, .portal-login .el-form) {
    --el-component-size: 48px;
    --el-border-radius-base: 4px;
    --el-border-color: var(--md-outline);
    --el-border-color-hover: var(--md-on-surface);
    --el-color-primary: var(--md-primary);
}
:is(.business-form, .el-dialog .el-form, .app-content .el-form, .portal-login .el-form)
    :is(.el-input__wrapper, .el-select__wrapper) {
    min-height: 48px;
}
:is(.business-form, .el-dialog .el-form, .app-content .el-form, .portal-login .el-form)
    :is(.el-input__wrapper.is-focus, .el-select__wrapper.is-focused):not(.is-disabled) {
    box-shadow: inset 0 0 0 2px var(--md-primary);
}
.business-form .field:has(> .field-caption) {
    position: relative;
    padding-top: 6px;
    --field-surface: var(--md-surface);
}
.business-form .field-caption {
    position: absolute;
    z-index: 2;
    inset-block-start: 0;
    inset-inline-start: 12px;
    padding-inline: 4px;
    background: var(--field-surface);
    color: #445264;
    font-size: 12px;
    font-weight: 500;
    line-height: 14px;
}
.business-form .field:focus-within .field-caption {
    color: var(--md-primary);
}
.business-form .field :is(.el-input__wrapper, .el-select__wrapper) {
    background: var(--field-surface, var(--md-surface));
}
:is(.business-form, .el-dialog .el-form) .el-input-number {
    height: 48px;
    line-height: 46px;
}
:is(.el-dialog .el-form, .app-content .el-form) .el-form-item__label {
    font-weight: 500;
    color: #364b65;
}
:is(.business-form, .catalog-form, .portal-login) .el-button {
    height: 40px;
    border-radius: 20px;
    padding-inline: 20px;
    font-weight: 550;
}
:is(.business-form, .catalog-form, .portal-login) .el-button--primary:not(.is-disabled) {
    background: var(--md-primary);
    border-color: var(--md-primary);
}
:is(.business-form, .catalog-form, .portal-login) .el-button--primary:not(.is-disabled):hover {
    background: #184e96;
    box-shadow: 0 2px 6px #19345230;
}
:is(.business-form, .catalog-form, .portal-login) .el-button--primary:not(.is-disabled):active {
    background: #123d77;
}
.el-dialog:has(.el-form) {
    --dialog-gutter: clamp(16px, 3vw, 24px);
    padding: 0;
    border: 1px solid #dce3ed;
    border-radius: 14px;
    box-shadow:
        0 18px 60px #13263c29,
        0 2px 8px #13263c12;
}
.el-dialog:has(.el-form) .el-dialog__header {
    padding: 18px 52px 16px var(--dialog-gutter);
    border-bottom: 1px solid var(--app-border);
}
.el-dialog:has(.el-form) .el-dialog__title {
    color: var(--app-text);
    font-size: 17px;
    font-weight: 600;
    line-height: 24px;
}
.el-dialog:has(.el-form) .el-dialog__body {
    padding: 20px var(--dialog-gutter) 4px;
    max-height: 65dvh;
    overflow-y: auto;
}
.el-dialog .el-form {
    --el-component-size: 38px;
    --el-border-radius-base: 7px;
    --el-border-color: #cbd4df;
    --el-border-color-hover: #91a3ba;
}
.el-dialog .el-form .el-form-item {
    margin-bottom: 20px;
}
.el-dialog .el-form :is(.el-input__wrapper, .el-select__wrapper) {
    min-height: 38px;
}
.el-dialog .el-form .el-textarea__inner {
    padding: 9px 12px;
}
.el-dialog .el-form .el-input-number {
    height: 38px;
    line-height: 36px;
}
.el-dialog
    .el-form
    .el-form-item:not(.is-error)
    :is(.el-input__wrapper.is-focus, .el-select__wrapper.is-focused, .el-textarea__inner:focus) {
    box-shadow:
        inset 0 0 0 1px var(--md-primary),
        0 0 0 3px #245dc112;
}
.el-dialog .el-form .is-error :is(.el-input__wrapper, .el-select__wrapper, .el-textarea__inner) {
    box-shadow: inset 0 0 0 1px var(--el-color-danger);
}
.el-dialog .el-form .el-form-item__error {
    position: static;
    width: 100%;
    padding-top: 5px;
    line-height: 16px;
}
.el-dialog:has(.el-form) .el-dialog__footer {
    padding: 14px var(--dialog-gutter);
    border-top: 1px solid var(--app-border);
    border-radius: 0 0 14px 14px;
    background: #f8fafc;
}
.el-dialog:has(.el-form) .el-dialog__footer .el-button {
    min-width: 76px;
    height: 36px;
    border-radius: 7px;
}
.business-form .form-actions .el-button--primary {
    min-width: 108px;
}
.login-wrap {
    min-height: 100dvh;
    display: grid;
    place-items: center;
    padding: 1rem;
    background: radial-gradient(ellipse at 18% 0%, #dce8f8, transparent 56%), var(--app-canvas);
}
@media (max-width: 700px) {
    .el-dialog {
        width: min(94vw, 600px) !important;
    }
}
</style>
