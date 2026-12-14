<template>
    <svg viewBox="0 0 180 104" aria-hidden="true" focusable="false">
        <path fill="var(--app-canvas)" d="M0 0h180v104H0z" />
        <path fill="var(--app-surface)" d="M40 0h140v16H40z" />
        <path fill="var(--app-sidebar)" d="M0 0h40v104H0z" />
        <rect fill="var(--app-brand)" x="6" y="5" width="7" height="7" rx="2" />
        <rect fill="var(--app-sidebar-active)" x="4" y="21" width="32" height="10" rx="2" />
        <g stroke="white" stroke-width="2.5" stroke-linecap="round">
            <path d="M17 8.5h14M9 26h1m5 0h13" />
            <path opacity=".48" d="M9 38h1m5 0h15M9 49h1m5 0h10M9 60h1m5 0h13M9 71h1m5 0h10" />
        </g>
        <path
            stroke="var(--app-muted)"
            opacity=".6"
            stroke-width="2"
            stroke-linecap="round"
            d="M48 8h20m79 0h1m6 0h1" />
        <circle cx="168" cy="8" r="4" fill="var(--app-accent)" />
        <g fill="var(--app-surface)">
            <rect x="48" y="23" width="38" height="21" rx="3" />
            <rect x="91" y="23" width="38" height="21" rx="3" />
            <rect x="134" y="23" width="38" height="21" rx="3" />
            <rect x="48" y="50" width="124" height="47" rx="3" />
        </g>
        <path stroke="var(--app-muted)" stroke-width="2" opacity=".45" d="M54 29h12m31 0h12m31 0h12M54 57h19" />
        <path stroke="var(--app-accent)" stroke-width="4" d="M54 37h17m26 0h14m29 0h19" />
        <path stroke="var(--app-border)" d="M55 68h110M55 79h110M55 90h110" />
        <path fill="var(--app-accent)" opacity=".13" d="M55 84l17-9 16 5 22-14 19 8 19-4 17-9v29H55z" />
        <path
            fill="none"
            stroke="var(--app-accent)"
            stroke-width="2"
            stroke-linejoin="round"
            d="M55 84l17-9 16 5 22-14 19 8 19-4 17-9" />
    </svg>
</template>

<style scoped>
svg {
    display: block;
    width: 100%;
}
</style>
