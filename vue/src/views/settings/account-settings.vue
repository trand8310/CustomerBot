<script setup lang="ts">
import { storeToRefs } from 'pinia';
import { useAccountSettingsStore } from '../../store/account-settings';
import { useRouter } from 'vue-router';
import { state, t } from '../../api';
import ChangePassword from '../change-password/change-password.vue';

const router = useRouter();
const settings = useAccountSettingsStore();
const { user, savingAvatar } = storeToRefs(settings);
</script>

<template>
    <section v-if="user" class="settings-group">
        <h2>{{ t('AccountDetails') }}</h2>
        <div class="setting">
            <span>{{ t('UserName') }}</span>
            <strong>{{ user.userName }}</strong>
        </div>
        <div v-if="user.name" class="setting">
            <span>{{ t('PersonName') }}</span>
            <strong>{{ user.name }}</strong>
        </div>
        <div v-if="user.emailAddress" class="setting">
            <span>{{ t('EmailAddress') }}</span>
            <strong>{{ user.emailAddress }}</strong>
        </div>
        <div v-if="state.session?.tenant" class="setting">
            <span>{{ t('CurrentTenant') }}</span>
            <strong>{{ state.session.tenant.name || state.session.tenant.tenancyName }}</strong>
        </div>
        <div v-if="state.supplierAccess" class="setting">
            <span>{{ t('SupplierName') }}</span>
            <strong>
                {{ state.supplierAccess.supplierName }} ·
                {{ t(state.supplierAccess.isManager ? 'PrimaryAccount' : 'SubAccount') }}
            </strong>
        </div>
        <div v-if="user.allowGravatar || user.useGravatar" class="setting">
            <div>
                {{ t('GravatarOption') }}
                <small>{{ t(user.allowGravatar ? 'GravatarHint' : 'GravatarOff') }}</small>
            </div>
            <el-switch
                :model-value="!!user.useGravatar"
                :loading="savingAvatar"
                :aria-label="t('GravatarOption')"
                @change="settings.changeAvatar(Boolean($event))" />
        </div>
    </section>
    <section v-if="router.hasRoute('update-password')" class="settings-group">
        <h2>{{ t('UpdatePassword') }}</h2>
        <ChangePassword embedded />
    </section>
</template>
<style scoped>
strong {
    max-width: 65%;
    overflow-wrap: anywhere;
    text-align: end;
    font-weight: 500;
    color: var(--app-muted);
}
</style>
