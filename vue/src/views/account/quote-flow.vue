<script setup lang="ts">
import { t } from '../../api';

const steps = [
    {
        title: 'AccountStepInquiry',
        path: 'M3 3h12l4 4v4M15 3v5h4M7 9h4m-4 4h2M3 3v18h8m8-2 3 3m-2-6a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
    },
    {
        title: 'AccountStepQuotation',
        path: 'M4 3h16v18l-4-2-4 2-4-2-4 2V3Zm11 4H10a2 2 0 0 0 0 4h4a2 2 0 0 1 0 4H9m3-10v2m0 8v2',
    },
    { title: 'AccountStepCompare', path: 'M3 3v18h18M7 17v-5m6 5V8m6 9V4' },
    {
        title: 'AccountStepAward',
        path: 'M15 15.4 17 22l-5-3-5 3 2-6.6M19 9a7 7 0 1 1-14 0 7 7 0 1 1 14 0ZM9 9l2 2 4-4',
    },
    {
        title: 'AccountStepConfirm',
        path: 'M8 5H5a1 1 0 0 0-1 1v15a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1V6a1 1 0 0 0-1-1h-3M8 2h8v5H8zM8 14l3 3 5-6',
    },
];
</script>
<template>
    <ol class="quote-flow" :aria-label="t('AccountWorkflow')">
        <li v-for="(step, index) in steps" :key="step.title" :style="{ '--delay': index * 1.5 + 's' }">
            <div class="node" aria-hidden="true">
                <svg
                    viewBox="0 0 24 24"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="1.55"
                    stroke-linejoin="round"
                    stroke-linecap="round">
                    <path :d="step.path" />
                </svg>
            </div>
            {{ t(step.title) }}
            <span v-if="index < steps.length - 1" class="connector" aria-hidden="true"></span>
        </li>
    </ol>
</template>
<style scoped>
.quote-flow {
    --size: clamp(42px, min(3.8vw, 6.1svh), 66px);
    display: grid;
    grid-template-columns: repeat(5, 1fr);
    list-style: none;
    margin: 0;
    padding: 0;
    color: #ecf6ff;
    font-size: clamp(13px, 1.03vw, 18px);
    font-weight: 500;
}
li {
    position: relative;
    display: flex;
    flex-direction: column;
    align-items: center;
    text-align: center;
    gap: 10px;
}
.node {
    width: var(--size);
    aspect-ratio: 1;
    display: grid;
    place-items: center;
    color: #c1eaff;
    border-radius: 50%;
    border: 1px solid #74cfff99;
    background: linear-gradient(150deg, #2665a368, #0f28598f);
    box-shadow:
        inset 0 0 14px #4098ff29,
        0 0 21px #1283ff21;
}
.node svg {
    width: 50%;
}
.connector {
    position: absolute;
    inset-inline-start: calc(50% + var(--size) / 2 + 8px);
    width: calc(100% - var(--size) - 16px);
    height: 1px;
    top: calc(var(--size) / 2);
    background: #70b9f285;
}
.connector::after {
    content: '';
    position: absolute;
    inset-inline-end: 1px;
    top: -2.5px;
    width: 6px;
    height: 6px;
    border-top: 1px solid #91ceff;
    border-inline-end: 1px solid #91ceff;
    transform: rotate(45deg);
}
@media (prefers-reduced-motion: no-preference) {
    .connector::before {
        content: '';
        position: absolute;
        inset-block-start: -1px;
        width: 26%;
        height: 3px;
        border-radius: 6px;
        background: linear-gradient(90deg, transparent, #85edff);
        filter: drop-shadow(0 0 4px #2bc8ff);
        opacity: 0;
        animation: transmit 6s var(--delay) linear infinite;
    }
    @keyframes transmit {
        0% {
            opacity: 0;
            inset-inline-start: 0;
        }
        4%,
        20% {
            opacity: 1;
        }
        25%,
        100% {
            opacity: 0;
            inset-inline-start: 75%;
        }
    }
}
@media (max-width: 940px) {
    .quote-flow {
        --size: 36px;
        font-size: 12px;
    }
    li {
        gap: 6px;
    }
}
</style>
