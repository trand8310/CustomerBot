import axios from 'axios';
import { ElMessage } from 'element-plus';
import { pinia, useSessionStore } from '../store';
import { i18n, loadMessages } from '../locales';
import { parseStoredToken, isTokenExpired } from '../utils/token';
import { readItem, storageKeys } from './storage';
import { clearToken, endExpiredSession } from './auth';
const base = (import.meta.env.VITE_API_BASE_URL || 'https://localhost:44311').replace(/\/$/, '');
export const state = useSessionStore(pinia);
export function cookie(name: string): string {
    return (
        document.cookie
            .split('; ')
            .find((x) => x.startsWith(name + '='))
            ?.split('=')
            .slice(1)
            .join('=') || ''
    );
}
export function hasSupplierRole(): boolean {
    if (!state.session?.user) return false;
    try {
        const storedAuth = parseStoredToken(readItem(storageKeys.auth));
        const token = storedAuth
            ? (isTokenExpired(storedAuth) ? '' : storedAuth.accessToken)
            : decodeURIComponent(cookie('Abp.AuthToken'));
        if (!token) return false;
        const payload = token.split('.')[1];
        const claims = JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/')));
        const roles = claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] ?? claims.role;
        return [roles].flat().includes('Supplier');
    } catch {
        return false;
    }
}
export function setCookie(name: string, value: string | number, maxAge?: number) {
    document.cookie = `${name}=${encodeURIComponent(value)}; path=/; SameSite=Lax${maxAge !== undefined ? `; max-age=${maxAge}` : ''}`;
}
export async function api(
    path: string,
    {
        method = 'GET',
        data,
        params,
        background = false,
    }: { background?: boolean; method?: string; data?: unknown; params?: Record<string, unknown> } = {}
): Promise<any> {
    // The current login flow stores credentials and context in Web Storage.
    // Keep Cookie fallback only for older sessions during migration.
    const storedAuth = parseStoredToken(readItem(storageKeys.auth));
    const token = storedAuth
        ? (isTokenExpired(storedAuth) ? '' : storedAuth.accessToken)
        : decodeURIComponent(cookie('Abp.AuthToken'));
    const tenant = readItem(storageKeys.tenantId) || decodeURIComponent(cookie('Abp.TenantId'));
    const culture = readItem(storageKeys.culture) || decodeURIComponent(cookie('Abp.Localization.CultureName'));
    const headers: Record<string, string> = {
        'Content-Type': 'application/json',
        'X-Requested-With': 'XMLHttpRequest',
    };
    if (token) headers.Authorization = `Bearer ${token}`;
    if (tenant) headers['Abp.TenantId'] = tenant;
    if (culture) headers['.AspNetCore.Culture'] = `c=${culture}|uic=${culture}`;
    try {
        const response = await axios.request({
            url: base + path,
            timeout: background ? 10000 : undefined,
            method,
            data,
            params: Object.fromEntries(
                Object.entries(params || {}).filter(([, v]) => v !== undefined && v !== null && v !== '')
            ),
            headers,
        });
        const result = response.data;
        if (result?.success === false)
            throw Object.assign(new Error(result.error?.message || 'Request failed'), { abp: result });
        return result && Object.prototype.hasOwnProperty.call(result, 'result') ? result.result : result;
    } catch (error: any) {
        const result = error.response?.data || error.abp;
        const details = result?.error?.validationErrors?.map((x: any) => x.message).join('\n');
        const message = details || result?.error?.details || result?.error?.message || error.message || t('NetworkRequestFailed', 'Network request failed');
        if (error.response?.status === 401 || result?.unAuthorizedRequest) {
            endExpiredSession();
        }
        if (!background) ElMessage.error(message);
        throw error;
    }
}
export const service = (name: string, action: string, options?: Parameters<typeof api>[1]) =>
    api(`/api/services/app/${name}/${action}`, options);
export async function initialize(options: { background?: boolean } = {}) {
    const template = import.meta.env.VITE_APP_BASE_URL || '';
    let tenantName = new URLSearchParams(location.search).get('abp_tenancy_name');
    if (template.includes('{TENANCY_NAME}')) {
        const [prefix, suffix] = template.split('{TENANCY_NAME}');
        if (location.href.startsWith(prefix)) {
            const rest = location.href.slice(prefix.length);
            const end = rest.indexOf(suffix);
            if (end > 0) tenantName = rest.slice(0, end);
        }
    }
    if (tenantName) {
        const tenant = await service('Account', 'IsTenantAvailable', {
            ...options,
            method: 'POST',
            data: { tenancyName: tenantName },
        });
        if (tenant.state === 1) setCookie('Abp.TenantId', tenant.tenantId);
    }
    // Both requests use the tenant resolved above and the same authentication headers.
    const [config, session] = await Promise.all([
        api('/AbpUserConfiguration/GetAll', options),
        service('Session', 'GetCurrentLoginInformations', options),
    ]);
    if (config) await loadMessages(config);
    state.config = config;
    state.session = session;
}
export function t(key: string, fallback?: string, ...args: any[]) {
    const locale = i18n.global.locale.value;

    // Prefer the active language, then the built-in English dictionary.
    // The caller-provided text is only the final fallback, never ahead of English.
    if (i18n.global.te(key, locale)) return String(i18n.global.t(key, args));
    if (i18n.global.te(key, 'en')) return String(i18n.global.t(key, args));

    if (fallback !== undefined) {
        return args.reduce((value, arg, index) => value.replaceAll(`{${index}}`, String(arg)), fallback);
    }
    return key;
}
export function permitted(name: string) {
    return !!state.config?.auth?.grantedPermissions?.[name];
}
export function logout() {
    // Clear both sessionStorage and localStorage before navigating.
    clearToken();
    setCookie('Abp.AuthToken', '', 0);
    setCookie('enc_auth_token', '', 0);
    state.$reset();
    location.replace('/account/login');
}
