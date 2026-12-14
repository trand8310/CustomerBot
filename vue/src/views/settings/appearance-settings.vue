<script setup lang="ts">
import { computed } from 'vue';
import { useFullscreen } from '@vueuse/core';
import { t } from '../../api';
import { useLanguageOptions } from '../../composables/language';
import { usePreferencesStore } from '../../store/preferences';
import { useThemeStore, themes } from '../../store/theme';
import SettingSwitch from './setting-switch.vue';
import ThemePreview from './theme-preview.vue';

const theme = useThemeStore();
const preferences = usePreferencesStore();
const { isFullscreen, isSupported, toggle } = useFullscreen();
const { languages, currentLanguage, changingLanguage, selectLanguage } = useLanguageOptions();
const saving = computed(() => changingLanguage.value || !!theme.pending);
</script>

<template>
    <section class="settings-group" aria-labelledby="theme-title">
        <header>
            <h2 id="theme-title">{{ t('InterfaceTheme') }}</h2>
            <small>{{ t(theme.synced ? 'ThemeSynced' : 'ThemeLocal') }}</small>
        </header>
        <div class="themes" role="radiogroup" aria-labelledby="theme-title">
            <label v-for="option in themes" :key="option.id" class="theme-choice">
                <input
                    type="radio"
                    name="theme"
                    :value="option.id"
                    :checked="theme.current === option.id"
                    :disabled="saving && theme.current !== option.id"
                    @change="theme.select(option.id)" />
                <ThemePreview :data-theme="option.id" />
                <span>
                    {{ t(option.label) }}
                    <i class="fa-solid fa-check" aria-hidden="true"></i>
                </span>
            </label>
        </div>

        <SettingSwitch v-model="theme.followDark" label="FollowDarkMode" hint="FollowDarkHint" :disabled="saving" />
    </section>
    <section class="settings-group">
        <h2>{{ t('DisplayOptions') }}</h2>
        <div v-if="languages.length" class="setting">
            <span>{{ t('InterfaceLanguage') }}</span>
            <el-select
                :model-value="currentLanguage?.name"
                :aria-label="t('InterfaceLanguage')"
                :disabled="saving"
                @change="selectLanguage">
                <template v-if="currentLanguage?.flag" #prefix>
                    <img :src="currentLanguage.flag" class="flag" alt="" />
                </template>
                <el-option
                    v-for="language in languages"
                    :key="language.name"
                    :label="language.displayName"
                    :value="language.name">
                    <img v-if="language.flag" :src="language.flag" class="flag" alt="" />
                    <span :lang="language.locale" dir="auto">{{ language.displayName }}</span>
                </el-option>
            </el-select>
        </div>

        <SettingSwitch v-model="preferences.quickTheme" label="ShowThemeShortcut" />
        <div v-if="isSupported" class="setting">
            <span>{{ t('Fullscreen') }}</span>
            <el-switch :model-value="isFullscreen" :aria-label="t('Fullscreen')" @change="toggle()" />
        </div>
    </section>
</template>
<style scoped>
.themes {
    display: grid;
    grid-template-columns: repeat(6, minmax(0, 1fr));
    gap: clamp(10px, 1.3cqi, 20px);
    margin-block: 2px 20px;
}
.theme-choice span {
    display: flex;
    align-items: center;
    justify-content: space-between;
}
.theme-choice {
    position: relative;
    display: flex;
    flex-direction: column;
    overflow: hidden;
    border: 1px solid var(--app-border);
    border-radius: 8px;
    cursor: pointer;
}
.theme-choice input {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    margin: 0;
    opacity: 0;
    cursor: inherit;
}
.theme-choice span {
    flex: 1;
    min-height: 42px;
    padding: 8px 12px;
    font-weight: 500;
    line-height: 1.4;
    gap: 6px;
    border-top: 1px solid var(--app-border);
    overflow-wrap: anywhere;
}
.theme-choice i {
    display: grid;
    place-items: center;
    flex: none;
    width: 17px;
    height: 17px;
    border: 1px solid var(--md-outline-variant);
    border-radius: 50%;
    color: transparent;
    font-size: 10px;
}
.theme-choice:hover {
    border-color: var(--el-color-primary-light-5);
}
.theme-choice:has(:checked) {
    color: var(--app-accent);
    border-color: var(--app-accent);
    outline: 1px solid var(--app-accent);
    background: var(--el-color-primary-light-9);
}
.theme-choice:has(:checked) i {
    border-color: transparent;
    background: var(--app-accent);
    color: var(--app-on-accent);
}
.theme-choice:has(:focus-visible) {
    outline: 2px solid var(--app-accent);
    outline-offset: 3px;
}

.flag {
    width: 18px;
    vertical-align: middle;
    border-radius: 2px;
}
.flag + span {
    margin-inline-start: 9px;
}

@container (max-width: 850px) {
    .themes {
        grid-template-columns: repeat(3, minmax(0, 1fr));
    }
}
@container (max-width: 510px) {
    .themes {
        grid-template-columns: repeat(2, minmax(0, 1fr));
    }
}
@container (max-width: 1000px) {
    .theme-choice span {
        padding-inline: 8px;
        font-size: 13px;
    }
}
</style>
