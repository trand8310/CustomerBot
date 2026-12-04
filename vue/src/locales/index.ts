import { ref } from 'vue';
import { createI18n } from 'vue-i18n';
import dayjs from 'dayjs';
import { builtInMessages, loadBuiltInMessages } from './messages';
import { defaultElementLocale, loadElementLocale, type ElementLocale } from './element';

export type LocaleConfig = Record<string, any>;

function normalizeLocale(name?: string): string {
    return (name || 'en').trim().replaceAll('_', '-');
}

function builtInLanguage(locale: string): string | undefined {
    const name = locale.toLowerCase();
    if (name === 'zh' || /^zh-(cn|hans)(-|$)/.test(name)) return 'zh';
    if (/^zh-(tw|hk|mo|hant)(-|$)/.test(name)) return 'zh-tw';
    if (name === 'ja' || name.startsWith('ja-')) return 'ja';
    if (name === 'ko' || name.startsWith('ko-')) return 'ko';
    if (name === 'en' || name.startsWith('en-')) return 'en';
    return undefined;
}

function mergeMessages(base: Record<string, any>, override: Record<string, any>): Record<string, any> {
    const result = { ...base };
    for (const [key, value] of Object.entries(override || {})) {
        if (value && typeof value === 'object' && !Array.isArray(value)) {
            const previous = result[key] && typeof result[key] === 'object' ? result[key] : {};
            result[key] = mergeMessages(previous, value);
        } else if (value !== undefined && value !== null) {
            result[key] = value;
        }
    }
    return result;
}

export const i18n = createI18n({
    legacy: false,
    locale: 'en',
    fallbackLocale: 'en',
    messages: { ...builtInMessages },
});

export const elementLocale = ref<ElementLocale>(defaultElementLocale);

const dayjsLoaders: Record<string, () => Promise<unknown>> = {
    'zh-cn': () => import('dayjs/locale/zh-cn'),
    'zh-tw': () => import('dayjs/locale/zh-tw'),
    ja: () => import('dayjs/locale/ja'),
    ko: () => import('dayjs/locale/ko'),
    fr: () => import('dayjs/locale/fr'),
    de: () => import('dayjs/locale/de'),
    es: () => import('dayjs/locale/es'),
    it: () => import('dayjs/locale/it'),
    nl: () => import('dayjs/locale/nl'),
    pt: () => import('dayjs/locale/pt'),
    'pt-br': () => import('dayjs/locale/pt-br'),
    ru: () => import('dayjs/locale/ru'),
    ar: () => import('dayjs/locale/ar'),
    fa: () => import('dayjs/locale/fa'),
    tr: () => import('dayjs/locale/tr'),
    vi: () => import('dayjs/locale/vi'),
};

function resolveDayjsLocale(locale: string): string {
    const name = locale.toLowerCase();
    if (name.startsWith('zh-hant') || name === 'zh-tw' || name === 'zh-hk' || name === 'zh-mo') return 'zh-tw';
    if (name === 'zh' || name.startsWith('zh-')) return 'zh-cn';
    if (name === 'pt-br') return 'pt-br';
    return name.split('-')[0];
}

/** Load ABP messages and synchronize Vue I18n, Element Plus and Day.js. */
export async function loadMessages(config: LocaleConfig): Promise<void> {
    const locale = normalizeLocale(config?.localization?.currentLanguage?.name);
    const builtInKey = builtInLanguage(locale);
    const builtIn = await loadBuiltInMessages(builtInKey);
    const backend = config?.localization?.sources?.CustomerBot || {};
    const messages = mergeMessages(builtIn, backend);

    i18n.global.setLocaleMessage(locale, messages);
    i18n.global.locale.value = locale;

    const root = document.documentElement;
    root.lang = locale;
    root.dir = ['ar', 'fa', 'he', 'ur'].includes(locale.split('-')[0].toLowerCase()) ? 'rtl' : 'ltr';

    elementLocale.value = await loadElementLocale(locale);

    const dateLocale = resolveDayjsLocale(locale);
    const loader = dayjsLoaders[dateLocale];
    if (loader) await loader();
    dayjs.locale(dateLocale);
}
