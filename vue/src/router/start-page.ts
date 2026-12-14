import type { Router } from 'vue-router';
import { hasSupplierRole, permitted } from '../api';
import { pinia } from '../store';
import { useNavigationStore } from '../store/navigation';
import { usePreferencesStore } from '../store/preferences';

export function availableStartPages(router: Router) {
    return useNavigationStore(pinia).pages.filter(({ page, menu }) => {
        if (menu === false || page === 'settings' || page === 'system-settings' || !router.hasRoute(page)) return false;
        const permission = router.resolve({ name: page }).meta.permission;
        return !permission || permitted(String(permission));
    });
}

export function startPage(router: Router) {
    const preferred = usePreferencesStore(pinia).startPage;
    const pages = availableStartPages(router);
    if (pages.some(({ page }) => page === preferred)) return preferred;
    return hasSupplierRole() && pages.some(({ page }) => page === 'supplier-inquiries') ? 'supplier-inquiries' : 'home';
}
