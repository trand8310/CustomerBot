import { computed } from 'vue';
import { api, setCookie, state } from '../api';
import { userApi } from '../api/users';
import { i18n, loadMessages } from '../locales';
import chinaFlag from '../locales/flags/cn.svg';
import usFlag from '../locales/flags/us.svg';

type ConfiguredLanguage = { name: string; displayName: string; icon?: string; isDisabled?: boolean };

const languageFlags: Record<string, string | undefined> = {
    'famfamfam-flags cn': chinaFlag,
    'famfamfam-flags us': usFlag,
    zh: chinaFlag,
    'zh-cn': chinaFlag,
    'zh-hans': chinaFlag,
    en: usFlag,
    'en-us': usFlag,
};

export function useLanguageOptions() {
    const languages = computed(() => {
        const configuredLanguages: ConfiguredLanguage[] = state.config?.localization?.languages ?? [];
        return configuredLanguages
            .filter((language) => !language.isDisabled)
            .map((language) => {
                const locale = language.name.replaceAll('_', '-').toLowerCase();
                return { ...language, locale, flag: languageFlags[language.icon || ''] || languageFlags[locale] };
            });
    });
    const currentLanguage = computed(() =>
        languages.value.find((language) => language.locale === i18n.global.locale.value.toLowerCase())
    );

    return { languages, currentLanguage };
}

/**
 * Change the application language without reloading the page.
 * The ABP preference remains the source of truth for authenticated users;
 * the culture cookie also covers anonymous pages and subsequent requests.
 */
export async function changeLanguage(languageName: string): Promise<void> {
    const name = languageName.trim();
    if (!name) return;

    const localization = state.config?.localization;
    const available = localization?.languages?.find(
        (language: { name: string; isDisabled?: boolean }) =>
            language.name.toLowerCase() === name.toLowerCase() && !language.isDisabled
    );

    if (localization?.languages?.length && !available) return;
    if ((localization?.currentLanguage?.name || '').toLowerCase() === name.toLowerCase()) return;

    // Persist first. Do not change the UI if the server rejects the preference.
    if (state.session?.user) await userApi.changeLanguage(name);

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
