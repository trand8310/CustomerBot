import { useEventListener, useIntervalFn } from '@vueuse/core';
import { onScopeDispose } from 'vue';
import { api, hasSupplierRole, state } from '../api';
import { getSupplierAccess } from '../api/supplier-members';

export function usePermissionSync() {
    let pending = false;
    let disposed = false;
    async function refresh() {
        if (document.hidden || pending || !state.session?.user) return;
        pending = true;
        try {
            const config = await api('/AbpUserConfiguration/GetAll', { background: true });
            if (!disposed && state.config && config?.auth?.grantedPermissions) {
                state.config.auth = config.auth;
            }
            if (!disposed && hasSupplierRole()) {
                const access = await getSupplierAccess();
                if (!disposed) state.supplierAccess = access;
            }
        } catch {
            // Retry on focus or the next interval with the last known permissions.
        } finally {
            pending = false;
        }
    }

    useIntervalFn(refresh, 30000);
    useEventListener(window, 'focus', refresh);
    useEventListener(document, 'visibilitychange', refresh);
    onScopeDispose(() => {
        disposed = true;
    });
}
