import { computed, ref } from 'vue';
import { usePreferredDark } from '@vueuse/core';
import { defineStore } from 'pinia';
import { service, state } from '../api';
import { preferenceKey, storedChoice } from './preferences';

// IDs match the CSS classes in CustomerBot.Configuration.Ui.UiThemes.
export const themes = [
    { id: 'blue', label: 'ThemeBlue' },
    { id: 'teal', label: 'ThemeTeal' },
    { id: 'deep-purple', label: 'ThemePurple' },
    { id: 'amber', label: 'ThemeAmber' },
    { id: 'red', label: 'ThemeRed' },
    { id: 'black', label: 'ThemeBlack' },
] as const;
type ThemeId = (typeof themes)[number]['id'];
const settingName = 'App.UiTheme';

export const useThemeStore = defineStore('theme', () => {
    const settings = computed(() => state.config?.setting?.values);
    const synced = computed(() => typeof settings.value?.[settingName] === 'string');
    const local = storedChoice(
        () => preferenceKey('theme'),
        themes.map(({ id }) => id),
        'blue'
    );
    const pending = ref<ThemeId>();
    const darkSystem = usePreferredDark();
    const followDark = storedChoice<boolean>(() => preferenceKey('followDark'), [true, false], false);
    const current = computed(() => {
        const saved = synced.value ? settings.value[settingName] : local.value;
        if (pending.value) return pending.value;
        if (followDark.value && darkSystem.value) return 'black';
        return themes.find((theme) => theme.id === saved)?.id ?? 'blue';
    });

    async function select(id: ThemeId) {
        if (pending.value || id === current.value) return;
        if (!synced.value) {
            local.value = id;
            if (darkSystem.value) followDark.value = false;
            return;
        }
        pending.value = id;
        try {
            await service('Configuration', 'ChangeUiTheme', { method: 'POST', data: { theme: id } });
            if (settings.value) settings.value[settingName] = id;
            if (darkSystem.value) followDark.value = false;
        } catch {
            // The API displays the error. Clearing the preview restores the last confirmed theme.
        } finally {
            pending.value = undefined;
        }
    }

    return { current, synced, pending, select, followDark };
});
