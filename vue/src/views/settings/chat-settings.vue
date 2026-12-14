<script setup lang="ts">
import { t } from '../../api';
import { usePreferencesStore } from '../../store/preferences';
import SettingSwitch from './setting-switch.vue';
const preferences = usePreferencesStore();
</script>
<template>
    <section class="settings-group">
        <header>
            <h2>{{ t('ChatMessages') }}</h2>
            <small>{{ t('DeviceSettingsHint') }}</small>
        </header>
        <div class="setting">
            <div>
                {{ t('ChatSendKey') }}
                <small>{{ t(preferences.chatShortcut === 'enter' ? 'ChatEnterHint' : 'ChatCtrlEnterHint') }}</small>
            </div>
            <el-select v-model="preferences.chatShortcut" :aria-label="t('ChatSendKey')">
                <el-option value="enter" label="Enter" />
                <el-option value="ctrl-enter" label="Ctrl / ⌘ + Enter" />
            </el-select>
        </div>
        <div class="setting">
            <span>{{ t('ChatContactOrder') }}</span>
            <el-select v-model="preferences.chatSort" :aria-label="t('ChatContactOrder')">
                <el-option value="unread" :label="t('ChatUnreadFirst')" />
                <el-option value="online" :label="t('ChatOnlineFirst')" />
                <el-option value="name" :label="t('ChatByName')" />
            </el-select>
        </div>
        <SettingSwitch v-model="preferences.chatBadge" label="ChatBadge" />
        <SettingSwitch v-model="preferences.chatImages" label="ChatImages" />
        <SettingSwitch v-model="preferences.chatTime" label="ChatTimestamps" />
    </section>
</template>
