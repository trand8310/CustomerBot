import router, { loadWorkspace } from './index';
import { getSupplierAccess } from '../api/supplier-members';
import { hasSupplierRole, state } from '../api';
import { settingsScope } from '../api/account';
import { fetchNavigation } from '../api/navigation';
import { pinia } from '../store';
import { collectPages, useNavigationStore } from '../store/navigation';

const pages = {
    'supplier-members': { component: () => import('../views/supplier-members/supplier-members.vue') },
    'supplier-inquiries': { component: () => import('../views/supplier-inquiries/supplier-inquiries.vue') },
    'supplier-offers': { component: () => import('../views/supplier-offers/supplier-offers.vue') },
    'purchase-inquiries': {
        component: () => import('../views/purchase-inquiries/purchase-inquiries.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'issue-inquiry': {
        component: () => import('../views/issue-inquiry/issue-inquiry.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'edit-inquiry': {
        component: () => import('../views/issue-inquiry/issue-inquiry.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'offer-history': {
        component: () => import('../views/offer-history/offer-history.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'compare-offers': {
        component: () => import('../views/compare-offers/compare-offers.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'award-archive': {
        component: () => import('../views/award-archive/award-archive.vue'),
        permission: 'Pages.Administration.PurchaseInquiries',
    },
    'product-catalog': {
        component: () => import('../views/product-catalog/product-catalog.vue'),
        permission: 'Pages.Administration.Products',
    },
    'supplier-catalog': {
        component: () => import('../views/supplier-catalog/supplier-catalog.vue'),
        permission: 'Pages.Administration.Suppliers',
    },
    home: { component: () => import('../views/home/home.vue') },
    users: { component: () => import('../views/users/users.vue'), permission: 'Pages.Administration.Users' },
    roles: { component: () => import('../views/roles/roles.vue'), permission: 'Pages.Administration.Roles' },
    tenants: { component: () => import('../views/tenants/tenants.vue'), permission: 'Pages.Tenants' },
    settings: { component: () => import('../views/settings/settings.vue') },
    'system-settings': {
        component: () => import('../views/settings/system-settings.vue'),
        get permission() {
            return `Pages.Administration.${settingsScope()}.Settings`;
        },
    },
    'update-password': { component: () => import('../views/change-password/change-password.vue') },
} as const;

function getPage(name: string) {
    if (!Object.hasOwn(pages, name)) throw new Error('Unknown navigation page: ' + name);
    return pages[name as keyof typeof pages];
}

export async function initializeNavigation(supplier = false) {
    const store = useNavigationStore(pinia);
    if (store.items) return;

    const [navigationItems, access] = await Promise.all([
        fetchNavigation(supplier),
        supplier && hasSupplierRole() ? getSupplierAccess().catch(() => null) : null,
        loadWorkspace(),
    ]);
    state.supplierAccess = access;
    const filterManagerPages = (items: typeof navigationItems): typeof navigationItems =>
        items
            .filter((item) => item.type !== 'page' || !item.supplierManager || access?.isManager)
            .map((item) => (item.type === 'group' ? { ...item, children: filterManagerPages(item.children) } : item));
    const items = filterManagerPages(navigationItems);
    const records = collectPages(items);
    const names = new Set<string>();
    const paths = new Set<string>();

    for (const record of records) {
        getPage(record.page);
        if (names.has(record.page) || paths.has(record.path)) {
            throw new Error('Duplicate navigation route: ' + record.page);
        }
        names.add(record.page);
        paths.add(record.path);
    }
    if (!names.has('home')) throw new Error('Missing default navigation page: home');

    for (const record of records) {
        const page = getPage(record.page);
        router.addRoute('app', {
            path: record.path,
            name: record.page,
            component: page.component,
            meta: { permission: 'permission' in page ? page.permission : undefined },
        });
    }

    store.items = items;
}
