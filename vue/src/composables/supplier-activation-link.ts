import { h } from 'vue';
import { ElMessageBox } from 'element-plus';
import { useRouter } from 'vue-router';

export function useSupplierActivationLink() {
    const router = useRouter();
    return async (result: { activationToken?: string; activationTenantId?: number | null }, userName?: string) => {
        if (!result.activationToken) return;
        const hash = new URLSearchParams({ token: result.activationToken });
        if (result.activationTenantId != null) hash.set('tenant', String(result.activationTenantId));
        const href = router.resolve({ name: 'supplier-activation', hash: '#' + hash }).href;
        const link = new URL(href, location.origin).href;
        await ElMessageBox.alert(
            h('div', [
                h('p', userName ? '登录名：' + userName : '请复制链接并发给账号使用人。链接在 24 小时内有效。'),
                h('input', { value: link, readonly: true, 'aria-label': '激活链接', style: { width: '100%' } }),
            ]),
            userName ? '账号激活链接（24 小时内有效）' : '账号激活链接',
            { confirmButtonText: '完成' }
        ).catch(() => undefined);
    };
}
