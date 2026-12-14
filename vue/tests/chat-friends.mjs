// Run against the CustomerBot Postman simulation as described in readme.md.
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.TEST_BASE_URL || 'http://localhost:8082/';
const browser = await chromium.launch({
    executablePath: process.env.BROWSER_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    headless: true,
});
const errors = [];

try {
    const page = await browser.newPage();
    page.setDefaultTimeout(10000);
    page.on('pageerror', (error) => errors.push(error.message));
    const entry = (
        friendUserId,
        friendTenantId,
        friendUserName,
        friendTenancyName,
        state = 1,
        unreadMessageCount = 0
    ) => ({
        friendUserId,
        friendTenantId,
        friendUserName,
        friendTenancyName,
        state,
        unreadMessageCount,
        isOnline: true,
    });
    let contacts = [
        entry(9, null, '张工', ''),
        entry(9, 3, '张工', '幕墙厂', 1, 3),
        entry(15, 7, '新申请', '钢构厂', 4),
        entry(20, 1, '待接受', '铝材厂', 3),
    ];
    let reject = false;
    const attempts = [];
    const respond = (route, result) => route.fulfill({ json: { success: true, result } });
    await page.route('**/Chat/GetUserChatFriendsWithSettings', (route) => respond(route, { friends: contacts }));
    await page.route('**/Chat/GetUserChatMessages?*', (route) => respond(route, { items: [] }));
    await page.route('**/Chat/MarkAllUnreadMessagesOfUserAsRead', (route) => respond(route, null));
    await page.route('**/Friendship/RemoveFriend**', (route) => {
        const req = route.request(),
            params = new URL(req.url()).searchParams;
        const id = params.get('UserId'),
            tenant = params.get('TenantId');
        attempts.push([req.method(), id, tenant]);
        if (reject) return route.fulfill({ status: 400, json: { success: false, error: { message: '未能删除好友' } } });
        contacts = contacts.filter(
            (c) => String(c.friendUserId) !== id || (c.friendTenantId?.toString() ?? null) !== tenant
        );
        return respond(route, null);
    });
    const row = (text) => page.locator('.friend-item').filter({ hasText: text });
    const menu = page.getByRole('menuitem', { name: '删除好友' });
    const box = page.locator('.el-message-box');
    const openMenu = async (label) => {
        await row(label).click({ button: 'right' });
        await menu.waitFor();
    };
    const confirm = async () => {
        await menu.click();
        await box.waitFor();
        await box.getByRole('button', { name: '删除', exact: true }).click();
    };
    await page.context().addCookies([{ url: base, name: 'Abp.Localization.CultureName', value: 'zh-CN' }]);
    await page.goto(base);
    await page.getByPlaceholder('用户名或邮箱').fill('admin');
    await page.getByPlaceholder('密码', { exact: true }).fill('password');
    await page.getByRole('button', { name: '登录', exact: true }).click();
    await page.waitForURL('**/app/home');
    await page.locator('.chat-launcher').click();
    for (const pending of ['新申请', '待接受']) {
        await row(pending).click({ button: 'right' });
        assert.equal(await menu.count(), 0);
    }
    await row('个人账户').click();
    const draft = page.locator('.message-composer textarea');
    await draft.fill('草稿');
    await openMenu('幕墙厂');
    await menu.click();
    await box.waitFor();
    assert.match(await box.innerText(), /张工.*幕墙厂/);
    await box.getByRole('button', { name: '取消' }).click();
    await box.waitFor({ state: 'hidden' });
    assert.equal(attempts.length, 0);

    reject = true;
    await openMenu('幕墙厂');
    await confirm();
    await page.getByText('未能删除好友', { exact: true }).waitFor();
    await box.waitFor({ state: 'hidden' });
    assert.equal(await page.locator('.friend-item').count(), 4);

    // Same user ID in two tenants. Removing one must keep the other conversation intact.
    reject = false;
    await openMenu('幕墙厂');
    await confirm();
    await row('幕墙厂').waitFor({ state: 'detached' });
    await box.waitFor({ state: 'hidden' });
    assert.equal(await draft.inputValue(), '草稿');
    assert.deepEqual(attempts, [
        ['DELETE', '9', '3'],
        ['DELETE', '9', '3'],
    ]);

    await page.setViewportSize({ width: 375, height: 740 });
    await page.locator('.friend-actions').click();
    await confirm();
    await page.locator('.conversation-header').waitFor({ state: 'detached' });
    assert.equal(await page.locator('.friend-item').count(), 2);
    assert.deepEqual(attempts[2], ['DELETE', '9', null]);
    await page.reload();
    await page.locator('.chat-launcher').click();
    await row('新申请').waitFor();
    assert.equal(await page.locator('.friend-item').count(), 2);
    assert.deepEqual(errors, []);
    console.log('Chat friend removal passed');
} finally {
    await browser.close();
}
