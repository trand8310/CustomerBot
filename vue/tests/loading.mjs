// Run after pnpm build. All backend calls are intercepted in a fresh browser context.
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
import { preview } from 'vite';

const server = await preview({ preview: { host: '127.0.0.1' } });
const base = server.resolvedUrls.local[0];
let browser;
try {
    browser = await chromium.launch({
        executablePath: process.env.BROWSER_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
        headless: true,
    });
    const page = await browser.newPage({ viewport: { width: 1280, height: 320 } });
    page.setDefaultTimeout(10000);
    const errors = [];
    const scripts = new Set();
    page.on('pageerror', (error) => errors.push(error.message));
    page.on('console', (message) => {
        if (/Failed to resolve (component|directive)/i.test(message.text())) errors.push(message.text());
    });
    let signedIn = false;
    await page.route('**/*', (route) => {
        const url = new URL(route.request().url());
        const path = url.pathname;
        if (url.origin === new URL(base).origin && !/\/(api|AbpUserConfiguration)\//.test(path)) {
            if (path.endsWith('.js')) scripts.add(path);
            return route.continue();
        }
        let result = { items: [], totalCount: 0 };
        if (path.endsWith('/AbpUserConfiguration/GetAll')) {
            result = {
                localization: { currentLanguage: { name: 'zh-CN' } },
                auth: {
                    grantedPermissions: {
                        'Pages.Administration.PurchaseInquiries': true,
                        'Pages.Administration.Users': true,
                    },
                },
            };
        } else if (path.endsWith('/TokenAuth/Authenticate')) {
            signedIn = true;
            result = { accessToken: 'test', encryptedAccessToken: '', expireInSeconds: 3600 };
        } else if (path.endsWith('/Session/GetCurrentLoginInformations')) {
            result = { user: signedIn ? { id: 1, userName: 'tester' } : null, application: {} };
        } else if (path.endsWith('/GetUserChatFriendsWithSettings')) {
            result = { friends: [] };
        } else if (path.endsWith('/GetDashboard')) {
            result = {
                waiting: 1,
                quoted: 0,
                awarded: 0,
                closed: 0,
                pending: [],
                trend: [{ date: '12-17', inquiries: 1, offers: 0 }],
            };
        }
        return route.fulfill({ headers: { 'Access-Control-Allow-Origin': '*' }, json: { success: true, result } });
    });
    const loaded = (name) => [...scripts].some((path) => path.startsWith('/assets/' + name + '-'));
    await page.goto(base);
    await page.getByPlaceholder('用户名或邮箱').fill('tester');
    assert.equal(loaded('layout'), false);
    assert.equal(loaded('notifications'), false);
    await page.getByPlaceholder('密码', { exact: true }).fill('password');
    await page.getByRole('button', { name: '登录', exact: true }).click();
    await page.waitForURL('**/app/home');
    await page.locator('.chat-launcher').waitFor();
    await page.locator('.charts').waitFor();
    assert.equal(loaded('layout'), true);
    assert.equal(loaded('zrender'), false);
    await page.locator('.charts').scrollIntoViewIfNeeded();
    await page.locator('.chart canvas').nth(1).waitFor();
    assert.equal(loaded('zrender'), true);
    assert.equal(loaded('vxe-table'), false);
    await page.goto(base + 'app/users');
    await page.locator('.vxe-table .vxe-header--column').first().waitFor();
    assert.equal(loaded('vxe-table'), true);
    assert.deepEqual(errors, []);
    console.log('PASS login, workspace, deferred charts and VXE table');
} finally {
    await browser?.close();
    await server.close();
}
