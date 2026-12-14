<script setup lang="ts">
import { elementLocale } from './locales';
import StartupGate from './components/startup-gate/startup-gate.vue';
</script>
<template>
    <el-config-provider :locale="elementLocale">
        <StartupGate><router-view /></StartupGate>
    </el-config-provider>
</template>
<style>
:root {
    --card-header-height: 56px;
    --el-border-radius-base: 5px;
    --app-font-family: "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Noto Sans SC Variable", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
    --el-font-family: var(--app-font-family);
    --el-font-size-base: 14px;
    --el-font-size-small: 13px;
    --el-font-size-extra-small: 12px;
}
:root:lang(zh) {
    --app-font-family: "Noto Sans SC Variable", "Inter", system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols 2", sans-serif;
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
.el-popper,
.el-table,
.vxe-table,
.el-menu {
    font-family: var(--app-font-family);
}
body {
    margin: 0;
    color: var(--app-text);
    background: var(--app-canvas);
    font-size: 14px;
    font-weight: 400;
    line-height: 1.55;
    -webkit-font-smoothing: auto;
    -moz-osx-font-smoothing: auto;
    font-kerning: normal;
    font-optical-sizing: auto;
    font-synthesis: none;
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
    outline: 2px solid var(--app-accent);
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
    --vxe-ui-layout-background-color: var(--app-surface);
    --vxe-ui-table-header-background-color: color-mix(in srgb, var(--app-canvas) 96%, var(--app-accent));
    --vxe-ui-table-row-hover-background-color: var(--el-color-primary-light-9);
    --vxe-ui-table-row-current-background-color: var(--el-color-primary-light-8);
    --vxe-ui-table-row-hover-current-background-color: var(--el-color-primary-light-7);
    --vxe-ui-table-border-color: var(--app-border);
}
[data-density='compact'] .app-content .vxe-table {
    --vxe-ui-table-row-height-small: 34px;
    --vxe-ui-table-cell-padding-small: 4px;
}
[data-density='relaxed'] .app-content .vxe-table {
    --vxe-ui-table-row-height-small: 52px;
    --vxe-ui-table-cell-padding-small: 14px;
}
.no-row-highlight .app-content .vxe-table {
    --vxe-ui-table-row-current-background-color: transparent;
    --vxe-ui-table-row-hover-current-background-color: var(--el-color-primary-light-9);
}
.no-row-highlight .app-content .row--current > .row-gutter::before {
    display: none;
}
.striped-rows .app-content .vxe-body--row:nth-child(even):not(.row--current, .row--hover),
.striped-rows.no-row-highlight .app-content .vxe-body--row:nth-child(even):not(.row--hover) {
    background-color: color-mix(in srgb, var(--app-canvas) 75%, var(--app-surface));
}
.app-content .vxe-table :is(.vxe-body--column, .vxe-header--column) > .vxe-cell {
    padding-inline: clamp(12px, 1.2vw, 18px);
}
.app-content .vxe-table .row-gutter {
    position: relative;
    font-variant-numeric: tabular-nums;
    color: var(--app-muted);
}
.app-content .vxe-body--row:not(.row--current):not(.row--hover) > .row-gutter,
.no-row-highlight .app-content .vxe-body--row:not(.row--hover) > .row-gutter {
    background-color: var(--app-canvas);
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
    color: var(--app-muted);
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
    color: var(--app-text);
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
    background: var(--el-color-primary-dark-2);
    box-shadow: 0 2px 6px #19345230;
}
:is(.business-form, .catalog-form, .portal-login) .el-button--primary:not(.is-disabled):active {
    background: color-mix(in srgb, var(--app-accent) 60%, var(--app-text));
}
.el-dialog:has(.el-form) {
    --dialog-gutter: clamp(16px, 3vw, 24px);
    padding: 0;
    border: 1px solid var(--app-border);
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
    --el-border-color: var(--md-outline-variant);
    --el-border-color-hover: var(--md-outline);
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
        0 0 0 3px var(--el-color-primary-light-9);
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
    background: var(--app-canvas);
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
