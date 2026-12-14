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
    const page = await browser.newPage({ locale: 'zh-CN' });
    page.setDefaultTimeout(10000);
    page.on('pageerror', (e) => errors.push(e.message));
    // Only the image state is under test. The .NET tests exercise the actual image generator.
    const pixel = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+X2bEAAAAASUVORK5CYII=';
    let count = 0;
    let images = 0;
    let mode = 'auto';
    let email = { smtpPort: 465, smtpEnableSsl: true, smtpUseAuthentication: true };
    const ok = (route, result) => route.fulfill({ json: { success: true, result } });
    await page.route('**/AbpUserConfiguration/GetAll', async (route) => {
        const response = await route.fetch();
        const json = await response.json();
        json.result.setting.values['App.UserManagement.UseCaptchaOnLogin'] = mode;
        json.result.auth.grantedPermissions['Pages.Administration.Tenant.Settings'] = true;
        await route.fulfill({ response, json });
    });
    await page.route('**/TokenAuth/GetLoginCaptcha', (route) => {
        images++;
        return ok(route, { enabled: true, image: pixel });
    });
    await page.route('**/TokenAuth/Authenticate', (route) => {
        const payload = route.request().postDataJSON();
        count++;
        if (payload.captchaCode === '3AWT7') return route.continue();
        return route.fulfill({
            status: 400,
            json: {
                success: false,
                error: { code: count === 1 ? 0 : count === 2 ? 31001 : 31002, message: '登录失败' + count },
            },
        });
    });
    await page.route('**/TenantSettings/*', (route) => {
        const action = route.request().url().split('/').pop();
        if (action === 'GetLoginAndEmailSettings')
            return ok(route, { loginCaptchaMode: mode, email, canSendTest: false });
        const payload = route.request().postDataJSON();
        if (action === 'ChangeLoginCaptcha') mode = payload.mode;
        else if (action === 'SaveEmail') email = { ...payload, smtpPassword: null, hasPassword: true };
        else return route.abort();
        return ok(route, null);
    });
    await page.context().addCookies([
        { name: 'Abp.Localization.CultureName', value: 'zh-CN', url: base },
        { name: 'Abp.TenantId', value: '1', url: base },
    ]);
    await page.goto(base);
    const button = page.locator('.login-button');
    const image = page.locator('.captcha-image img');
    const code = page.getByPlaceholder('输入 5 位字符');
    const credentials = async () => {
        await page.getByPlaceholder('用户名或邮箱').fill('admin');
        await page.getByPlaceholder('密码', { exact: true }).fill('password');
    };
    await credentials();
    await button.click();
    await page.getByText('登录失败1', { exact: true }).waitFor();
    assert.equal(await image.count(), 0);
    await button.click();
    await image.waitFor();
    await image.click();
    await image.waitFor();
    await code.fill('WRONG');
    await button.click();
    await page.getByText('登录失败3', { exact: true }).waitFor();
    await image.waitFor();
    assert.equal(await code.inputValue(), '');
    assert.equal(images, 3);
    await page.reload();
    await image.waitFor();
    await credentials();
    await code.fill('3AWT7');
    await button.click();
    await page.waitForURL('**/app/home');
    await page.goto(base + 'app/system-settings');
    await page.getByText('启用', { exact: true }).click();
    const save = page.getByRole('button', { name: '保存', exact: true });
    await save.click();
    await page.getByText('保存成功').first().waitFor();
    assert.equal(mode, 'enabled');
    await page.getByRole('link', { name: '邮件服务' }).click();
    const field = (name) => page.getByLabel(name, { exact: true });
    assert.equal(await field('SMTP 服务器').inputValue(), '');
    await field('发件邮箱').fill('local@example.com');
    await field('发件人名称').fill('我的工厂');
    await field('SMTP 服务器').fill('smtp.local.example.com');
    await field('SMTP 账号').fill('local');
    await field('密码或授权码').fill('test-only');
    await save.click();
    await page.getByPlaceholder('留空保留已保存的密码').waitFor();
    assert.equal(await field('密码或授权码').inputValue(), '');
    assert.equal(email.smtpHost, 'smtp.local.example.com');
    assert.deepEqual(errors, []);
    console.log('PASS login captcha, refresh, tenant login and SMTP settings');
} finally {
    await browser.close();
}
