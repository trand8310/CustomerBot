import { defineAsyncComponent, h } from 'vue';
import { createRouter, createWebHistory } from 'vue-router';
import { state, permitted } from '../api';
import { startPage } from './start-page';

const notFound = () => import('../views/errors/not-found.vue');
// The initial "/" redirect matches /app before the session check. Only mount
// the workspace (including chat and notifications) after StartupGate admits it.
export const loadWorkspace = () => import('../layout/layout.vue');
const Workspace = defineAsyncComponent(loadWorkspace);
const router = createRouter({
    history: createWebHistory(import.meta.env.BASE_URL),
    routes: [
        {
            path: '/supplier/login',
            name: 'supplier-portal',
            redirect: (to) => ({ name: 'login', query: to.query }),
        },
        { path: '/', redirect: (to) => ({ name: 'app', query: to.query, hash: to.hash }) },
        { path: '/app/procurement-workflow', redirect: '/app/home' },
        { path: '/account/login', name: 'login', component: () => import('../views/account/account.vue') },
        {
            path: '/account/supplier-activation',
            name: 'supplier-activation',
            component: () => import('../views/account/supplier-activation.vue'),
        },
        { path: '/account/register', name: 'register', component: () => import('../views/account/account.vue') },
        {
            path: '/app',
            name: 'app',
            component: { render: () => h(Workspace) },
            children: [{ path: ':pathMatch(.*)*', name: 'app-not-found', component: notFound }],
        },
        { path: '/:pathMatch(.*)*', name: 'not-found', component: notFound },
    ],
});

router.beforeEach((to) => {
    if (!state.config) return true;
    if (to.matched.some((record) => record.name === 'app') && !state.session?.user)
        return { name: 'login', query: { redirect: to.fullPath } };
    if (to.name === 'app' && router.hasRoute('home')) return { name: startPage(router), query: to.query, hash: to.hash };
    if (to.meta.permission && !permitted(String(to.meta.permission))) return { name: 'home' };
    if ((to.name === 'login' || to.name === 'register') && state.session?.user && !to.query.account)
        return { name: 'app' };
    return true;
});
export default router;
