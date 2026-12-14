// Run against the CustomerBot Postman simulation as described in readme.md.
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.TEST_BASE_URL || 'http://localhost:8082/';
const browser = await chromium.launch({
    executablePath: process.env.BROWSER_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    headless: true,
});
const errors = [];

async function openPersonalMenu(page) {
    assert.equal(await page.locator('.app-sidebar').getByText('个人设置', { exact: true }).count(), 0);
    await page.locator('.topbar .account').click();
    await page.locator('.account-menu').getByText('个人设置', { exact: true }).click();
}

async function openSettings(user) {
    const page = await browser.newPage();
    page.setDefaultTimeout(10000);
    page.on('pageerror', (error) => errors.push(error.message));
    await page.context().addCookies([{ url: base, name: 'Abp.Localization.CultureName', value: 'zh-CN' }]);
    await page.goto(base);
    await page.getByPlaceholder('用户名或邮箱').fill(user);
    await page.getByPlaceholder('密码', { exact: true }).fill('password');
    await page.getByRole('button', { name: '登录', exact: true }).click();
    await page.waitForURL(user === 'admin' ? '**/app/home' : '**/app/supplier-inquiries');
    await openPersonalMenu(page);
    await page.getByRole('heading', { name: '界面主题' }).waitFor();
    return page;
}

async function checkTheme(page, id) {
    await page.locator(`html[data-theme="${id}"] input[name="theme"]:checked[value="${id}"]`).waitFor();
    await page.locator('input[name="theme"]:disabled').first().waitFor({ state: 'hidden' });
    assert.equal(await page.locator('html').getAttribute('data-vxe-ui-theme'), id === 'black' ? 'dark' : 'light');
    assert.equal(await page.locator('html.dark').count(), Number(id === 'black'));
}

async function section(page, id) {
    const link = page.locator('#settings-link-' + id);
    await link.click();
    await page.locator('#settings-link-' + id + '[aria-current="page"]').waitFor();
    assert.equal(new URL(page.url()).searchParams.get('section') || 'appearance', id);
    assert.equal(await page.locator('[data-tab="settings"]').count(), 1);
}
// Detail fixtures let the browser check prefill and draft preservation without creating or submitting documents.
async function verifyBusinessDrafts(page) {
    const inquiry = {
        id: 407,
        number: 'RFQ-TEST',
        title: '测试询价',
        issuedAt: new Date().toISOString(),
        revision: 1,
        version: 'c08836ef-0f0f-4a39-b15f-7a8a827db0bd',
        closesAt: new Date(Date.now() + 86400_000).toISOString(),
        canEdit: true,
        deliveryAddress: '原有地址',
        notes: '原有说明',
        attachments: [],
        lines: [
            {
                id: 40701,
                productId: 1,
                productName: '钢板',
                material: 'Q355B',
                specification: '100×200',
                unit: '件',
                quantity: 1,
                awarded: false,
                invitations: [{ supplierId: 1, supplierName: '演示厂商', quote: null }],
            },
        ],
    };
    const respond = (route) => route.fulfill({ json: { result: inquiry, success: true } });
    await page.route('**/SupplierQuote/GetInquiry?*', respond);
    await page.setViewportSize({ width: 1280, height: 850 });
    const def = page.locator('.settings textarea');
    await def.fill('默认报价备注');
    await page.goto(base + 'app/supplier-inquiries?id=407');
    await page.getByRole('button', { name: '提交报价', exact: true }).first().click();
    const notes = page.locator('.offer-notes textarea');
    assert.equal(await notes.inputValue(), '默认报价备注');
    await notes.fill('未提交的报价');
    await page.locator('[data-tab="settings"] a').click();
    await def.fill('新默认备注');
    await page.locator('[data-tab="supplier-inquiries"] a').click();
    assert.equal(await notes.inputValue(), '未提交的报价');

    // Switch roles in the same browser without explicitly logging out first.
    await page.goto(base + 'account/login?account=admin');
    await page.getByPlaceholder('密码', { exact: true }).fill('password');
    await page.getByRole('button', { name: '登录', exact: true }).click();
    await page.waitForURL('**/app/home');
    await page.goto(base + 'app/settings?section=business');
    assert.equal(await page.getByRole('textbox', { name: '送货地址' }).inputValue(), '');
    await section(page, 'appearance');
    await checkTheme(page, 'teal');
    await page.route('**/PurchaseInquiry/Get?*', respond);
    await page.goto(base + 'app/edit-inquiry?id=407');
    const address = page.getByPlaceholder('填写收货地点或工厂地址');
    assert.equal(await address.inputValue(), '原有地址');
    await address.fill('修改暂未提交');
    await openPersonalMenu(page);
    await page.locator('#settings-link-business').click();
    await page.getByRole('textbox', { name: '送货地址' }).fill('新默认地址');
    await page.locator('[data-tab="edit-inquiry"] a').click();
    assert.equal(await address.inputValue(), '修改暂未提交');
}

try {
    const page = await openSettings('admin');
    const row = (label) => page.locator('.setting').filter({ hasText: label });
    const toggle = (label) => row(label).locator('.el-switch').click();
    const select = async (label, value) => {
        await row(label).locator('.el-select').click();
        await page.getByRole('option', { name: value, exact: true }).click();
    };
    const checked = (label) => page.getByRole('switch', { name: label, exact: true }).isChecked();
    const palettes = new Set();
    for (const id of ['blue', 'teal', 'deep-purple', 'amber', 'red', 'black']) {
        await page.locator(`input[name="theme"][value="${id}"]`).check();
        await checkTheme(page, id);
        palettes.add(await page.locator('.app-sidebar').evaluate((el) => getComputedStyle(el).backgroundColor));
    }
    assert.equal(palettes.size, 6);
    await page.reload();
    await checkTheme(page, 'black');

    // Reject one write and verify the previous account theme is restored.
    await page.route(
        '**/Configuration/ChangeUiTheme',
        (route) => route.fulfill({ status: 503, json: { success: false, error: { message: 'Theme save failed' } } }),
        { times: 1 }
    );
    await page.getByRole('radio', { name: '经典蓝' }).click();
    await page.getByText('Theme save failed').waitFor();
    await checkTheme(page, 'black');
    await page.getByRole('button', { name: '切换主题' }).click();
    await page.getByRole('menuitem', { name: '松石青' }).click();
    await checkTheme(page, 'teal');

    await page.emulateMedia({ colorScheme: 'dark' });
    await toggle('系统使用深色外观');
    await checkTheme(page, 'black');
    await page.emulateMedia({ colorScheme: 'light' });
    await checkTheme(page, 'teal');
    await toggle('系统使用深色外观');
    await select('界面语言', 'English');
    await page.getByRole('heading', { name: 'Personal settings' }).waitFor();
    await checkTheme(page, 'teal');
    await select('Interface language', '简体中文');
    await section(page, 'workspace');
    await toggle('展开桌面侧栏');
    await page.locator('.customerbot-layout.collapsed').waitFor();
    await page.locator('.menu-toggle').click();
    assert.ok(await page.getByRole('switch', { name: '展开桌面侧栏' }).isChecked());
    await toggle('固定顶栏和标签栏');
    await page.locator('.customerbot-layout.header-fixed').waitFor();
    await select('登录后打开', '发起询价');

    await section(page, 'tables');
    await page.goBack();
    await page.locator('#settings-link-workspace.selected').waitFor();
    await page.goForward();
    await page.locator('#settings-link-tables.selected').waitFor();
    await select('默认每页条数', '每页 20 条');
    const rowHeight = () =>
        page
            .locator('.settings .vxe-body--row')
            .first()
            .evaluate((el) => el.clientHeight);
    const standard = await rowHeight();
    await select('表格行距', '紧凑');
    assert.ok((await rowHeight()) < standard);
    await select('表格行距', '宽松');
    assert.ok((await rowHeight()) > standard);
    await toggle('隔行显示底色');
    await page.locator('.striped-rows').waitFor();
    await toggle('高亮选中行');
    await page.locator('.no-row-highlight').waitFor();

    await section(page, 'business');
    await toggle('要求厂商提供发票');
    await row('送货地址').locator('input').fill('模拟一号仓');
    await page.goto(base + 'app');
    await page.waitForURL('**/app/issue-inquiry');
    assert.equal(await page.getByPlaceholder('填写收货地点或工厂地址').inputValue(), '模拟一号仓');
    assert.ok(await page.getByRole('checkbox', { name: '要求厂商提供发票' }).isChecked());
    await openPersonalMenu(page);
    await section(page, 'notifications');
    const subscriptions = row('接收系统通知');
    await subscriptions.waitFor();
    const saveToggle = async (label, endpoint) => {
        const response = page.waitForResponse(
            (res) => res.request().method() === 'POST' && res.url().endsWith(endpoint)
        );
        await toggle(label);
        assert.ok((await response).ok());
        await page.locator('.save-status .fa-spinner').waitFor({ state: 'detached' });
    };
    const subscribe = (label) => saveToggle(label, '/NotificationPreferences/SaveSettings');
    if (!(await checked('接收系统通知'))) await subscribe('接收系统通知');
    const previous = await checked('新用户注册');
    await page.route(
        '**/NotificationPreferences/SaveSettings',
        (route) =>
            route.fulfill({
                status: 503,
                json: { success: false, error: { message: 'Subscription save failed' } },
            }),
        { times: 1 }
    );
    await toggle('新用户注册');
    await page.getByText('Subscription save failed').waitFor();
    assert.equal(await checked('新用户注册'), previous);
    // Switching sections during a slow write must preserve the pending state.
    let release;
    const deferred = new Promise((resolve) => {
        release = resolve;
    });
    await page.route(
        '**/NotificationPreferences/SaveSettings',
        async (route) => {
            await deferred;
            await route.continue();
        },
        { times: 1 }
    );
    await toggle('新用户注册');
    await page.locator('.save-status .fa-spinner').waitFor();
    await section(page, 'chat');
    await section(page, 'notifications');
    assert.ok(await page.getByRole('switch', { name: '新用户注册' }).isDisabled());
    release();
    await page.locator('.save-status .fa-spinner').waitFor({ state: 'detached' });
    assert.equal(await checked('新用户注册'), !previous);
    await subscribe('接收系统通知');
    await page.reload();
    await subscriptions.waitFor();
    assert.equal(await checked('接收系统通知'), false);
    assert.equal(await checked('新用户注册'), !previous);
    assert.ok(await page.getByRole('switch', { name: '新用户注册' }).isDisabled());
    await subscribe('接收系统通知');
    await subscribe('新用户注册');
    await toggle('站内通知弹窗');
    await section(page, 'chat');
    await select('发送快捷键', 'Ctrl / ⌘ + Enter');
    await toggle('自动加载图片预览');
    await page.reload();
    await row('发送快捷键').getByText('Ctrl / ⌘ + Enter', { exact: true }).waitFor();
    assert.equal(await checked('自动加载图片预览'), false);
    await section(page, 'account');
    await page.getByText('admin@example.com').waitFor();
    const avatar = '使用 Gravatar 聊天头像';
    const oldAvatar = await checked(avatar);
    await saveToggle(avatar, '/Session/ChangeGravatarPreference');
    await page.reload();
    assert.equal(await checked(avatar), !oldAvatar);
    await saveToggle(avatar, '/Session/ChangeGravatarPreference');
    await page.getByLabel('当前密码').fill('password');
    await page.getByLabel('新密码', { exact: true }).fill('Password2');
    await page.getByLabel('确认新密码').fill('Password2');
    const passwordChange = page.waitForResponse('**/Account/ChangePassword');
    await page.getByRole('button', { name: '保存', exact: true }).click();
    assert.ok((await passwordChange).ok());
    await page.waitForFunction(
        () => document.querySelector('.settings input[autocomplete="current-password"]')?.value === ''
    );
    await page.locator('#settings-link-account.selected').waitFor();
    await page.locator('.app-sidebar .el-sub-menu__title').filter({ hasText: '系统管理' }).click();
    const request = page.waitForRequest((r) => r.method() === 'GET' && r.url().includes('/User/GetAll'));
    await page.getByRole('menuitem', { name: '用户', exact: true }).click();
    assert.equal(new URL((await request).url()).searchParams.get('MaxResultCount'), '20');
    await page.locator('.account').click();
    await page.locator('.account-menu').getByText('个人设置').click();
    await page.waitForURL('**/app/settings');
    await page.reload();
    await checkTheme(page, 'teal');
    assert.equal(await page.locator('[data-tab="users"]').count(), 1);
    await section(page, 'notifications');
    assert.equal(await checked('站内通知弹窗'), false);
    await section(page, 'workspace');
    await toggle('刷新后恢复标签页');
    assert.equal(await page.locator('[data-tab="users"]').count(), 1);
    await page.reload();
    await page.locator('#settings-link-workspace.selected').waitFor();
    assert.equal(await page.locator('[data-tab="users"]').count(), 0);
    assert.equal(await page.getByRole('switch', { name: '刷新后恢复标签页' }).isChecked(), false);

    const supplier = await openSettings('procurement-supplier');
    await supplier.getByRole('radio', { name: '鸢尾紫' }).check();
    await checkTheme(supplier, 'deep-purple');
    await supplier.reload();
    await checkTheme(supplier, 'deep-purple');
    await supplier.setViewportSize({ width: 360, height: 740 });
    for (const id of ['appearance', 'workspace', 'tables', 'chat', 'account', 'notifications', 'business']) {
        await section(supplier, id);
        assert.ok(await supplier.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
        if (id === 'notifications') {
            await supplier.getByRole('switch', { name: '接收系统通知' }).waitFor({ state: 'attached' });
            assert.equal(await supplier.locator('.subscription').count(), 0);
        }
    }
    await supplier.getByText('报价有效天数').waitFor();
    assert.equal(await supplier.getByText('送货地址').count(), 0);
    await verifyBusinessDrafts(supplier);
    await section(page, 'appearance');
    await page.reload();
    await checkTheme(page, 'teal');
    // Older installations without App.UiTheme should keep browser preferences independently.
    await page.route('**/AbpUserConfiguration/GetAll', async (route) => {
        const response = await route.fetch();
        const json = await response.json();
        delete json.result.setting;
        await route.fulfill({ response, json });
    });
    await page.reload();
    await checkTheme(page, 'blue');
    await page.getByRole('radio', { name: '琥珀橙' }).check();
    await page.reload();
    await checkTheme(page, 'amber');
    await page.unroute('**/AbpUserConfiguration/GetAll');
    await page.reload();
    await checkTheme(page, 'teal');
    await page.route('**/AbpUserConfiguration/GetAll', async (route) => {
        const response = await route.fetch();
        const json = await response.json();
        json.result.auth.grantedPermissions = {};
        await route.fulfill({ response, json });
    });
    await page.goto(base + 'app/settings?section=business');
    await page.waitForURL('**/app/settings');
    await checkTheme(page, 'teal');
    assert.equal(await page.locator('#settings-link-business').count(), 0);
    await page.goto(base + 'app');
    await page.waitForURL('**/app/home');
    assert.deepEqual(errors, []);
    console.log(
        'PASS seven settings pages, themes, history, defaults, subscriptions, account isolation and permissions'
    );
} finally {
    await browser.close();
}
