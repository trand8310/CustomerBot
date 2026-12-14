<template>
    <section class="procurement-panel">
        <header v-if="$slots.heading || $slots.actions" class="card-heading">
            <slot name="heading" />
            <div v-if="$slots.actions" class="actions"><slot name="actions" /></div>
        </header>
        <div class="procurement-body">
            <slot />
            <slot name="pager" />
        </div>
    </section>
</template>
<style scoped>
.procurement-panel {
    min-width: 0;
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: 16px;
    box-shadow: 0 2px 8px #1831520d;
}
header {
    display: flex;
    align-items: center;
    gap: 12px;
    flex-wrap: wrap;
    padding: 8px 20px;
    background: var(--md-container);
    border-radius: 15px 15px 0 0;
    border-bottom: 1px solid var(--app-border);
}
.actions {
    margin-inline-start: auto;
    display: flex;
    align-items: center;
    gap: 8px;
    max-width: 100%;
    flex-wrap: wrap;
}
.procurement-body {
    min-width: 0;
    padding: 16px;
}
.procurement-body :deep(.business-form) {
    max-width: 1100px;
    margin-inline: auto;
    padding: clamp(2px, 1.4vw, 20px);
}
.procurement-body :deep(.fields) {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: 20px 24px;
}
.procurement-body :deep(.field) {
    display: flex;
    flex-direction: column;
    justify-content: flex-end;
    min-width: 0;
    gap: 7px;
    color: var(--app-text);
    font-size: 13px;
    font-weight: 550;
}
.procurement-body :deep(.field .el-input-number),
.procurement-body :deep(.field .el-date-editor) {
    width: 100%;
    min-width: 0;
}
.procurement-body :deep(.form-actions) {
    margin-top: 24px;
    padding-top: 16px;
    border-top: 1px solid var(--app-border);
    display: flex;
    justify-content: flex-end;
    gap: 8px;
}
.procurement-body :deep(.business-form h3) {
    display: flex;
    align-items: center;
    gap: 9px;
    font-size: 19px;
    font-weight: 550;
    color: var(--md-on-surface);
    margin: 26px 0 16px;
}
.procurement-body :deep(.business-form h3:first-child) {
    margin-top: 0;
}
@media (max-width: 900px) {
    .procurement-body :deep(.fields) {
        grid-template-columns: repeat(2, minmax(0, 1fr));
    }
}
@media (max-width: 620px) {
    .procurement-body :deep(.fields) {
        grid-template-columns: minmax(0, 1fr);
        gap: 14px;
    }
}
</style>
