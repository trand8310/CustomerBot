import { service } from './index';
import { crudApi } from './crud';
import type { Product, Supplier } from './procurement';

type Archive<T> = Omit<T, 'id'> & { id: number };
export type ProductArchive = Omit<Archive<Product>, 'drawing'> & { drawing: string | null };
export type SupplierArchive = Omit<Archive<Supplier>, 'terms'> & {
    terms: string | null;
    accountLinked: boolean;
    accountUserName: string | null;
    activationPending?: boolean;
    activationToken?: string;
    activationTenantId?: number | null;
};
export function renewSupplierActivation(id: number): Promise<SupplierArchive> {
    return service('Supplier', 'RenewActivation', { method: 'POST', data: { id } });
}
export function activateSupplierAccount(data: { token: string; tenantId: number | null; password: string }) {
    return service('SupplierAccountActivation', 'Activate', { method: 'POST', data });
}
export const catalogApi = { products: crudApi('Product'), suppliers: crudApi('Supplier') };

async function allRecords<T extends { id: number }>(kind: keyof typeof catalogApi): Promise<T[]> {
    const records: T[] = [];
    let skip = 0;
    while (true) {
        const page: { items: T[]; totalCount: number } = await catalogApi[kind].getAll({
            SkipCount: skip,
            MaxResultCount: 100,
        });
        records.push(...page.items);
        skip += page.items.length;
        if (!page.items.length || skip >= page.totalCount) return records;
    }
}

export const getProducts = async (): Promise<Product[]> =>
    (await allRecords<ProductArchive>('products')).map((product) => ({
        ...product,
        id: String(product.id),
        drawing: product.drawing ?? '',
    }));

export const getSuppliers = async (): Promise<Supplier[]> =>
    (await allRecords<SupplierArchive>('suppliers')).map(({ id, name, contact, phone, capabilities, terms }) => ({
        id: String(id),
        name,
        contact,
        phone,
        capabilities,
        terms: terms ?? '',
    }));
