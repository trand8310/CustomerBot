import { api, service, state } from './index';

export const captchaSetting = 'App.UserManagement.UseCaptchaOnLogin';
export const settingsScope = () =>
    state.config?.multiTenancy?.isEnabled && !state.session?.tenant ? 'Host' : 'Tenant';
export const accountApi = {
    captcha: (clientId: string) => api('/api/TokenAuth/GetLoginCaptcha', { method: 'POST', data: { clientId } }),
    authenticate: (data: unknown) => api('/api/TokenAuth/Authenticate', { method: 'POST', data }),
    register: (data: unknown) => service('Account', 'Register', { method: 'POST', data }),
    isTenantAvailable: (tenancyName: string) =>
        service('Account', 'IsTenantAvailable', { method: 'POST', data: { tenancyName } }),
};
