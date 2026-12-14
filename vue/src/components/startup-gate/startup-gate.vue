<script setup lang="ts">
import axios from 'axios';
import { computed, onMounted, onScopeDispose, ref } from 'vue';
import { useEventListener } from '@vueuse/core';
import { useRoute, useRouter } from 'vue-router';
import { cookie, hasSupplierRole, initialize, state } from '../../api';
import { readItem, storageKeys } from '../../api/storage';
import { builtInLanguage } from '../../locales';
import { startupMessages } from '../../locales/startup';
import { initializeNavigation } from '../../router/navigation';
import { startNotifications } from '../../services/notifications';

type Phase = 'connecting' | 'waiting' | 'offline' | 'failed' | 'ready';
const route = useRoute();
const router = useRouter();
const phase = ref<Phase>('connecting');
const visible = ref(false);
const preferredLanguage = ref(readItem(storageKeys.culture) || cookie('Abp.Localization.CultureName') || navigator.language);
const language = computed(() => {
    const name = state.config?.localization?.currentLanguage?.name || preferredLanguage.value || 'zh';
    const locale = name.trim().replaceAll('_', '-');
    return builtInLanguage(locale) ?? (/^zh-/i.test(locale) ? 'zh' : 'en');
});
const copy = computed(() => startupMessages[language.value]);
const pending = ref(false);
let disposed = false;
let retryDelay = 3000;
let retryTimer: number | undefined;
let displayTimer: number | undefined;

function isTemporary(error: unknown) {
    if (!axios.isAxiosError(error)) return false;
    const status = error.response?.status;
    return status === undefined || status === 408 || status >= 500;
}

async function connect(manual = false) {
    if (pending.value || disposed || phase.value === 'ready') return;
    window.clearTimeout(retryTimer);
    if (route.name === 'supplier-activation') {
        phase.value = 'ready';
        return;
    }
    if (!navigator.onLine && !manual) {
        phase.value = route.name === 'login' ? 'ready' : 'offline';
        return;
    }
    pending.value = true;
    phase.value = 'connecting';
    try {
        await initialize({ background: true });
        if (disposed) return;
        if (!state.config) throw new Error('Missing startup configuration');
        await initializeNavigation(hasSupplierRole());
        if (disposed) return;
        await router.replace({ path: route.path, query: route.query, hash: route.hash, force: true });
        if (disposed) return;
        phase.value = 'ready';
        if (state.session?.user) void startNotifications();
    } catch (error) {
        if (disposed) return;
        preferredLanguage.value = state.config?.localization?.currentLanguage?.name || preferredLanguage.value;
        state.config = null;
        if (route.name === 'login') phase.value = 'ready';
        else if (!navigator.onLine) phase.value = 'offline';
        else if (isTemporary(error)) {
            phase.value = 'waiting';
            retryTimer = window.setTimeout(connect, retryDelay);
            retryDelay = Math.min(retryDelay * 2, 30000);
        } else phase.value = 'failed';
    } finally {
        pending.value = false;
    }
}

useEventListener(window, 'offline', () => {
    if (phase.value === 'ready') return;
    window.clearTimeout(retryTimer);
    phase.value = 'offline';
});
useEventListener(window, 'online', () => {
    if (phase.value !== 'offline') return;
    retryDelay = 3000;
    if (pending.value) phase.value = 'connecting';
    else void connect();
});
onMounted(() => {
    displayTimer = window.setTimeout(() => { visible.value = true; }, 200);
    void connect();
});
onScopeDispose(() => {
    disposed = true;
    window.clearTimeout(displayTimer);
    window.clearTimeout(retryTimer);
});
</script>
<template>
    <slot v-if="phase === 'ready'" />
    <main v-else-if="visible" class="startup-screen" :lang="language">
        <section class="startup-card" aria-labelledby="startup-title">
            <div class="startup-brand">
                <i class="fa-solid fa-industry" aria-hidden="true"></i>
                {{ copy.brand }}
            </div>
            <div role="status" aria-live="polite" aria-atomic="true">
                <h1 id="startup-title">{{ copy[phase] }}</h1>
                <p>{{ copy[`${phase}Hint`] }}</p>
            </div>
            <div v-if="phase === 'connecting'" class="connection-track" aria-hidden="true"><span></span></div>
            <el-button v-else type="primary" :disabled="pending" @click="connect(true)">
                <i class="fa-solid fa-arrow-rotate-right" aria-hidden="true"></i>{{ copy.retry }}
            </el-button>
        </section>
    </main>
</template>
<style scoped>
.startup-screen {
    min-height: 100dvh;
    display: grid;
    place-items: center;
    padding: 20px;
    background: var(--app-canvas);
}
.startup-card {
    width: min(100%, 420px);
    padding: clamp(24px, 5vw, 36px);
    background: var(--app-surface);
    border: 1px solid var(--app-border);
    border-radius: 16px;
    box-shadow: 0 12px 40px #1836540c;
}
.startup-brand {
    display: flex;
    align-items: center;
    gap: 10px;
    color: var(--app-muted);
    font-weight: 500;
}
.startup-brand i {
    display: grid;
    place-items: center;
    width: 32px;
    height: 32px;
    border-radius: 9px;
    color: var(--app-accent);
    background: var(--el-color-primary-light-9);
}
.startup-card h1 {
    margin: 24px 0 8px;
    color: var(--app-text);
    font-size: 1.375rem;
    line-height: 1.4;
}
.startup-card p {
    margin: 0;
    color: var(--app-muted);
    line-height: 1.65;
}
.startup-card .el-button {
    min-height: 40px;
    margin-top: 22px;
}
.el-button i { margin-inline-end: 8px; }
.connection-track {
    height: 3px;
    overflow: hidden;
    margin-top: 24px;
    border-radius: 3px;
    background: var(--el-color-primary-light-9);
}
.connection-track span {
    display: block;
    width: 40%;
    height: 100%;
    border-radius: inherit;
    background: var(--app-accent);
    animation: connecting 1.6s ease-in-out infinite alternate;
}
@keyframes connecting { to { transform: translateX(150%); } }
@media (prefers-reduced-motion: reduce) {
    .connection-track span { animation: none; }
}
</style>
