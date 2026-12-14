import { computed } from 'vue';
import { defineStore } from 'pinia';
import { useStorage } from '@vueuse/core';
import { z } from 'zod';
import { hasSupplierRole, permitted, state } from '../api';
import { scopes, units } from '../api/procurement';
import { preferenceKey } from './preferences';

export const businessLimits = {
    days: 3650,
    address: 256,
    inquiryNotes: 2000,
    terms: 256,
    freight: 99_999_999_999_999.99,
    quoteNotes: 1000,
};
const days = z.number().int().min(0).max(businessLimits.days).catch(0);
const schema = z.object({
    sealedBids: z.boolean().catch(false),
    requiresInvoice: z.boolean().catch(false),
    deadlineDays: days,
    deliveryAddress: z.string().max(businessLimits.address).catch(''),
    inquiryNotes: z.string().max(businessLimits.inquiryNotes).catch(''),
    productUnit: z.enum(units).catch('件'),
    paymentTerms: z.string().max(businessLimits.terms).catch(''),
    quoteScope: z.enum(scopes).catch('包工包料'),
    taxRate: z.number().min(0).max(100).multipleOf(0.01).catch(13),
    freight: z.number().min(0).max(businessLimits.freight).multipleOf(0.01).catch(0),
    validityDays: days,
    quoteNotes: z.string().max(businessLimits.quoteNotes).catch(''),
});
export type BusinessDefaults = z.infer<typeof schema>;

export const useBusinessPreferencesStore = defineStore('businessPreferences', () => {
    const supplier = computed(() => hasSupplierRole());
    const canInquire = computed(() => !supplier.value && permitted('Pages.Administration.PurchaseInquiries'));
    const canCreateProducts = computed(() => !supplier.value && permitted('Pages.Administration.Products'));
    const canCreateSuppliers = computed(() => !supplier.value && permitted('Pages.Administration.Suppliers'));
    const canQuote = computed(() => supplier.value && !!state.supplierAccess?.canQuote);
    const available = computed(
        () => canInquire.value || canCreateProducts.value || canCreateSuppliers.value || canQuote.value
    );
    const defaults = useStorage(() => preferenceKey('business'), schema.parse({}), undefined, {
        flush: 'sync',
        shallow: true,
        writeDefaults: false,
        serializer: {
            read(raw) {
                try {
                    return schema.parse(JSON.parse(raw));
                } catch {
                    return schema.parse({});
                }
            },
            write: (value) => JSON.stringify(value),
        },
        onError() {
            // Keep in-memory defaults usable when storage is blocked.
        },
    });
    function update(changes: Partial<BusinessDefaults>) {
        // Preserve the empty fallback when a different account has no saved preferences.
        defaults.value = schema.parse({ ...defaults.value, ...changes });
    }
    return { available, canInquire, canCreateProducts, canCreateSuppliers, canQuote, defaults, update };
});
