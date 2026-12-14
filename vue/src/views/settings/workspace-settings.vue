<script setup lang="ts">
import { computed } from 'vue';
import { useRouter } from 'vue-router';
import { hasSupplierRole, permitted, state, t } from '../../api';
import { availableStartPages, startPage } from '../../router/start-page';
import { usePreferencesStore } from '../../store/preferences';
import SettingSwitch from './setting-switch.vue';

const router = useRouter();
const preferences = usePreferencesStore();
const startPages = computed(() => availableStartPages(router));
const canViewDashboard = computed(() =>
    hasSupplierRole() ? !!state.supplierAccess : permitted('Pages.Administration.PurchaseInquiries')
);
const canViewWorkflow = computed(
    () => canViewDashboard.value || (!hasSupplierRole() && permitted('Pages.Administration.Products'))
);
</script>
<template>
    <section class="settings-group">
        <header>
            <h2>{{ t('NavigationLayout') }}</h2>
            <small>{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div v-if="startPages.length > 1" class="setting">
            <span>{{ t('StartPage') }}</span>
            <el-select
                :model-value="startPage(router)"
                :aria-label="t('StartPage')"
                @change="preferences.startPage = $event">
                <el-option
                    v-for="page in startPages"
                    :key="page.page"
                    :value="page.page"
                    :label="page.titleKey ? t(page.titleKey, page.title) : page.title" />
            </el-select>
        </div>
        <SettingSwitch
            v-model="preferences.desktopSidebarOpen"
            label="ExpandDesktopSidebar"
            hint="DesktopSidebarHint" />
        <SettingSwitch v-model="preferences.singleMenu" label="SingleOpenMenu" />
        <SettingSwitch v-model="preferences.stickyHeader" label="FixedHeader" />
        <SettingSwitch v-model="preferences.breadcrumbs" label="ShowBreadcrumbs" />
        <SettingSwitch v-model="preferences.showTabs" label="ShowWorkspaceTabs" />
        <SettingSwitch v-model="preferences.restoreTabs" label="RestoreWorkspaceTabs" hint="RestoreWorkspaceHint" />
        <SettingSwitch v-model="preferences.showFooter" label="ShowAppFooter" />
    </section>
    <section v-if="canViewWorkflow" class="settings-group">
        <h2>{{ t('Workbench') }}</h2>
        <SettingSwitch v-if="canViewDashboard" v-model="preferences.charts" label="ShowDashboardCharts" />
        <SettingSwitch v-model="preferences.workflow" label="ShowWorkflowGuide" />
    </section>
</template>
