import { service } from './index';
import { crudApi } from './crud';
export const userApi = {
    ...crudApi('User'),
    getRoles: () => service('User', 'GetRoles'),
    resetPassword: (data: unknown) => service('User', 'ResetPassword', { method: 'POST', data }),
    changePassword: (data: { currentPassword: string; newPassword: string }) =>
        service('Account', 'ChangePassword', { method: 'POST', data }),
    changeLanguage: (languageName: string) =>
        service('Session', 'ChangeLanguage', { method: 'POST', data: { languageName } }),
};
