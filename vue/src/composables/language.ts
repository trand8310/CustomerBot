import { computed, ref } from 'vue';
import { api, setCookie, state } from '../api';
import { storageKeys, writeItem } from '../api/storage';
import { userApi } from '../api/users';
import { i18n, loadMessages } from '../locales';
import chinaFlag from '../locales/flags/cn.svg';
import usFlag from '../locales/flags/us.svg';
import japanFlag from '../locales/flags/jp.svg';
import koreaFlag from '../locales/flags/kr.svg';
import taiwanFlag from '../locales/flags/tw.svg';

type ConfiguredLanguage = { name: string; displayName: string; icon?: string; isDisabled?: boolean };

function normalizeLanguageName(name?: string): string {
    return (name || '').trim().replaceAll('_', '-').toLowerCase();
}

const languageFlags: Record<string, string | undefined> = {
    'famfamfam-flags cn': chinaFlag,
    'famfamfam-flags us': usFlag,
    zh: chinaFlag,
    'zh-cn': chinaFlag,
    'zh-hans': chinaFlag,
    'zh-tw': taiwanFlag,
    'zh-hant': taiwanFlag,
    'zh-hant-tw': taiwanFlag,
    'famfamfam-flags tw': taiwanFlag,
    en: usFlag,
    'en-us': usFlag,
    ja: japanFlag,
    'ja-jp': japanFlag,
    'famfamfam-flags jp': japanFlag,
    ko: koreaFlag,
    'ko-kr': koreaFlag,
    'famfamfam-flags kr': koreaFlag,
};

const changingLanguage = ref(false);

export function useLanguageOptions() {
    const languages = computed(() => {
        const configuredLanguages: ConfiguredLanguage[] = state.config?.localization?.languages ?? [];
        return configuredLanguages
            .filter((language) => !language.isDisabled)
            .map((language) => {
                const locale = normalizeLanguageName(language.name);
                const icon = language.icon?.trim().toLowerCase() || '';
                return { ...language, locale, flag: languageFlags[icon] || languageFlags[locale] };
            });
    });
    const currentLanguage = computed(() =>
        languages.value.find((language) => language.locale === normalizeLanguageName(i18n.global.locale.value))
    );

    async function selectLanguage(name: string) {
        if (changingLanguage.value || name === currentLanguage.value?.name) return;
        changingLanguage.value = true;
        try {
            await changeLanguage(name);
        } catch {
            // The API layer already displays the server error.
        } finally {
            changingLanguage.value = false;
        }
    }
    return { languages, currentLanguage, changingLanguage, selectLanguage };
}

/**
 * Change the application language without reloading the page.
 * The ABP preference remains the source of truth for authenticated users;
 * web storage and the culture cookie also cover anonymous pages and subsequent requests.
 */
export async function changeLanguage(languageName: string): Promise<void> {
    const name = languageName.trim();
    if (!name) return;

    const localization = state.config?.localization;
    const available = localization?.languages?.find(
        (language: { name: string; isDisabled?: boolean }) =>
            normalizeLanguageName(language.name) === normalizeLanguageName(name) && !language.isDisabled
    );

    if (localization?.languages?.length && !available) return;
    if (normalizeLanguageName(i18n.global.locale.value) === normalizeLanguageName(name)) return;

    // Persist first. Do not change the UI if the server rejects the preference.
    if (state.session?.user) await userApi.changeLanguage(name);

    writeItem(storageKeys.culture, name);
    setCookie('Abp.Localization.CultureName', name, 5 * 365 * 86400);

    // Reload ABP localization resources using the new culture cookie.
    // Otherwise the old language's CustomerBot dictionary would overwrite the built-in fallback.
    try {
        const nextConfig = await api('/AbpUserConfiguration/GetAll');
        state.config = nextConfig;
        await loadMessages(nextConfig);
    } catch {
        // Keep the switch usable if refreshing configuration fails; use the built-in fallback.
        await loadMessages({ localization: { currentLanguage: { name }, sources: { CustomerBot: {} } } });
    }
}
