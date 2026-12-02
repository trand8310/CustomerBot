import { z } from 'zod';

const text = z.string().trim().min(1, '请填写必填项');
export const units = ['件', 'kg', '吨'] as const;
export type Unit = (typeof units)[number];
export const productSchema = z.object({
    name: text,
    material: text,
    specification: text,
    unit: z.enum(units),
    kgPerPiece: z.number().positive().nullable(),
    drawing: z.string().trim(),
});
export const supplierSchema = z.object({
    name: text,
    contact: text,
    phone: text,
    capabilities: text,
    terms: z.string().trim(),
});
export type Product = z.infer<typeof productSchema> & { id: string };
export type Supplier = z.infer<typeof supplierSchema> & { id: string };
export const scopes = ['包工包料', '来料加工'] as const;
export function money(value: number | null) {
    return value === null ? '缺少单件重量' : value.toLocaleString('zh-CN', { style: 'currency', currency: 'CNY' });
}
