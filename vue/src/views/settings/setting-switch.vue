<script setup lang="ts">
import { t } from '../../api';
defineProps<{ label: string; hint?: string; disabled?: boolean }>();
const enabled = defineModel<boolean>({ required: true });
</script>
<template>
    <div class="setting">
        <div>
            {{ t(label) }}
            <small v-if="hint">{{ t(hint) }}</small>
        </div>
        <el-switch v-model="enabled" :aria-label="t(label)" :disabled="disabled" />
    </div>
</template>
