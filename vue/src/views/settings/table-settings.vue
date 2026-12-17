<script setup lang="ts">
import { computed } from 'vue';
import { VxeColumn, VxeTable } from '../../plugins/vxe-table';
import { t } from '../../api';
import { densities, pageSizes, usePreferencesStore } from '../../store/preferences';
import SettingSwitch from './setting-switch.vue';
const preferences = usePreferencesStore();
const labels = { compact: 'DensityCompact', standard: 'DensityStandard', relaxed: 'DensityRelaxed' };
const preview = computed(() => [
    { name: t('DefaultPageSize'), value: t('RowsPerPage', undefined, preferences.pageSize) },
    { name: t('RowDensity'), value: t(labels[preferences.density]) },
    { name: t('StripeRows'), value: t(preferences.stripedRows ? 'Yes' : 'No') },
    { name: t('HighlightCurrentRow'), value: t(preferences.highlightRow ? 'Yes' : 'No') },
]);
</script>
<template>
    <section class="settings-group">
        <header>
            <h2>{{ t('TablePreferences') }}</h2>
            <small>{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div class="setting">
            <div>
                {{ t('DefaultPageSize') }}
                <small>{{ t('PageSizeHint') }}</small>
            </div>
            <el-select v-model="preferences.pageSize" :aria-label="t('DefaultPageSize')">
                <el-option
                    v-for="size in pageSizes"
                    :key="size"
                    :value="size"
                    :label="t('RowsPerPage', undefined, size)" />
            </el-select>
        </div>
        <SettingSwitch
            v-model="preferences.rememberListState"
            label="ListState"
            :hint="preferences.restoreTabs ? 'ListStateHint' : 'ListStateDisabled'"
            :disabled="!preferences.restoreTabs" />
        <div class="setting">
            <span>{{ t('RowDensity') }}</span>
            <el-select v-model="preferences.density" :aria-label="t('RowDensity')">
                <el-option v-for="density in densities" :key="density" :value="density" :label="t(labels[density])" />
            </el-select>
        </div>
        <SettingSwitch v-model="preferences.stripedRows" label="StripeRows" />
        <SettingSwitch v-model="preferences.highlightRow" label="HighlightCurrentRow" />
    </section>
    <section class="settings-group">
        <h2>{{ t('TablePreview') }}</h2>
        <VxeTable border size="small" :data="preview" :row-config="{ isHover: true }">
            <VxeColumn type="seq" width="46" title="#" align="center" />
            <VxeColumn field="name" :title="t('PreferenceName')" min-width="112" />
            <VxeColumn field="value" :title="t('CurrentValue')" min-width="96" />
        </VxeTable>
    </section>
</template>
