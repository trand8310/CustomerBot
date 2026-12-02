import { service } from './index';

export interface SupplierAccess {
    supplierId: number;
    supplierName: string;
    isManager: boolean;
    primaryUserName?: string | null;
    canQuote: boolean;
}

export interface SupplierMemberInput {
    name: string;
    userName: string;
    emailAddress: string;
    canQuote: boolean;
}

export interface SupplierMember extends SupplierMemberInput {
    id: number;
    isActive: boolean;
    activationPending: boolean;
    activationToken?: string;
    activationTenantId?: number | null;
}

export function getSupplierAccess(): Promise<SupplierAccess | null> {
    return service('SupplierMember', 'GetMyAccess', { background: true });
}

export const supplierMemberApi = {
    list: (): Promise<SupplierMember[]> => service('SupplierMember', 'GetMembers'),
    create: (data: SupplierMemberInput & { initialPassword?: string }): Promise<SupplierMember> =>
        service('SupplierMember', 'Create', { method: 'POST', data }),
    update: (data: Pick<SupplierMember, 'id' | 'isActive' | 'canQuote'>): Promise<SupplierMember> =>
        service('SupplierMember', 'Update', { method: 'PUT', data }),
    renewActivation: (id: number): Promise<SupplierMember> =>
        service('SupplierMember', 'RenewActivation', { method: 'POST', data: { id } }),
};
