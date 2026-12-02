const http = require('http');
const activationToken = 'A'.repeat(64);
const wrap = (result) => ({ result, success: true, error: null, unAuthorizedRequest: false, __abp: true });
const seed = {
    Product: [],
    Supplier: [],
    User: [
        {
            id: 1,
            userName: 'admin',
            name: 'Admin User',
            fullName: 'Admin User',
            emailAddress: 'admin@example.com',
            isActive: true,
            roleNames: ['ADMIN'],
        },
    ],
    Role: [{ id: 1, name: 'Admin', normalizedName: 'ADMIN', displayName: 'Admin', description: '' }],
    Tenant: [{ id: 1, tenancyName: 'Default', name: 'Default', isActive: true }],
};
http.createServer(async (req, res) => {
    const url = new URL(req.url, 'http://localhost');
    const body = req.body || {};
    const send = (code, result) => {
        res.writeHead(code, {
            'Content-Type': 'application/json',
            'Access-Control-Allow-Origin': '*',
            'Access-Control-Allow-Methods': 'GET,POST,PUT,DELETE,OPTIONS',
            'Access-Control-Allow-Headers': '*',
        });
        res.end(JSON.stringify(result));
    };
    if (req.method === 'OPTIONS') return send(200, {});
    const ok = (x) => send(200, wrap(x));
    if (url.pathname === '/AbpUserConfiguration/GetAll')
        return ok({
            auth: {
                grantedPermissions: {
                    'Pages.Users': true,
                    'Pages.Roles': true,
                    'Pages.Tenants': true,
                    'Pages.Products': true,
                    'Pages.Suppliers': true,
                    'Pages.PurchaseInquiries': true,
                },
            },
            multiTenancy: { isEnabled: true },
            localization: {
                sources: { CustomerBot: {} },
                languages: [{ name: 'en', displayName: 'English' }],
                currentLanguage: { name: 'en' },
            },
        });
    const supplierToken = 'mock.' + Buffer.from(JSON.stringify({ role: 'Supplier' })).toString('base64url') + '.mock';
    const isSupplier = req.headers.authorization === 'Bearer ' + supplierToken;
    if (url.pathname === '/api/TokenAuth/Authenticate')
        return ok({
            accessToken: body.userNameOrEmailAddress === 'procurement-supplier' ? supplierToken : 'test-token',
            encryptedAccessToken: 'encrypted',
            expireInSeconds: 3600,
        });
    if (url.pathname === '/api/services/app/Session/GetCurrentLoginInformations')
        return ok({
            application: { version: 'test' },
            user: isSupplier
                ? { id: 2, userName: 'procurement-supplier', name: 'Demo Supplier' }
                : req.headers.authorization
                  ? { id: 1, userName: 'admin', name: 'Admin User' }
                  : null,
            tenant: req.headers['abp.tenantid'] ? { id: 1, tenancyName: 'Default', name: 'Default' } : null,
        });
    if (url.pathname === '/api/services/app/Account/IsTenantAvailable')
        return ok(body.tenancyName === 'Default' ? { state: 1, tenantId: 1 } : { state: 3 });
    if (url.pathname === '/api/services/app/Account/Register') return ok({ canLogin: false });
    if (url.pathname === '/api/services/app/SupplierAccountActivation/Activate' && req.method === 'POST') {
        if (body.token !== activationToken || !(await pm.state.get('customerbot.pendingActivation'))) {
            return send(400, { success: false, error: { message: '激活链接无效或已过期。' } });
        }
        await pm.state.set('customerbot.pendingActivation', false);
        return ok(null);
    }
    if (url.pathname === '/api/services/app/SupplierMember/GetMyAccess')
        return ok(isSupplier ? { supplierId: 1, supplierName: '演示厂商', isManager: false, canQuote: true } : null);
    if (url.pathname === '/api/services/app/ProcurementInbox/GetRecent')
        return ok({ unread: 0, items: [] });
    if (url.pathname.startsWith('/api/services/app/ProcurementInbox/Mark')) return ok(null);
    const procurement = url.pathname.match(/^\/api\/services\/app\/(PurchaseInquiry|SupplierQuote)\/(\w+)$/);
    if (procurement) {
        const [, area, action] = procurement;
        if (isSupplier !== (area === 'SupplierQuote')) return send(403, { success: false });
        const key = 'customerbot.procurement';
        const records = (await pm.state.get(key)) || { inquiries: [], quotes: [], awards: [], changes: [] };
        records.changes ||= [];
        const id = Number(url.searchParams.get('Id') || body.id || body.lineId);
        const page = (rows) =>
            ok({
                items: rows.slice(
                    Number(url.searchParams.get('SkipCount') || 0),
                    Number(url.searchParams.get('SkipCount') || 0) +
                        Number(url.searchParams.get('MaxResultCount') || 10)
                ),
                totalCount: rows.length,
            });
        const inquiry = records.inquiries.find((row) => row.id === id);
        const byLine = records.inquiries.find((row) => row.lines.some((line) => line.id === id));
        if (action === 'GetAll' || action === 'GetInvitations') return page(records.inquiries);
        if (action === 'GetChanges') return ok(records.changes.filter((row) => row.inquiryId === id).reverse());
        if (action === 'GetVersions' || action === 'GetQuoteVersions') {
            const selected = records.quotes.find((row) => row.id === id);
            return ok(selected ? records.quotes.filter((row) => row.lineId === selected.lineId &&
                row.supplierId === selected.supplierId).reverse() : []);
        }
        if (action === 'Get' || action === 'GetInquiry') {
            if (!inquiry) return send(404, { success: false });
            const responded = inquiry.lines.some((line) =>
                line.invitations.some((invite) => invite.quote || invite.declinedAt)
            );
            const open = !inquiry.voidedAt && !inquiry.closedAt && Date.parse(inquiry.closesAt) > Date.now();
            return ok({
                ...inquiry,
                canEdit: !responded && open,
                canDelete: !responded && !inquiry.voidedAt,
                canClose: open,
                canVoid: !inquiry.voidedAt && !inquiry.lines.some((line) => line.awarded),
            });
        }
        if (action === 'Delete') {
            records.changes.push({ id: records.changes.length + 1, inquiryId: id, action: '删除',
                actorName: 'Admin User', at: new Date().toISOString(), snapshotJson: JSON.stringify(inquiry) });
            records.inquiries = records.inquiries.filter((row) => row.id !== id);
            await pm.state.set(key, records);
            return ok(null);
        }
        if (action === 'Close' || action === 'Void') {
            if (action === 'Close') inquiry.closedAt = new Date().toISOString();
            else {
                inquiry.voidedAt = new Date().toISOString();
                inquiry.voidReason = body.reason;
            }
            records.changes.push({ id: records.changes.length + 1, inquiryId: id, action: action === 'Close' ? '提前截止' : '作废',
                actorName: 'Admin User', at: new Date().toISOString(), snapshotJson: JSON.stringify(inquiry) });
            await pm.state.set(key, records);
            return ok(inquiry);
        }
        if (action === 'GetHistory' || action === 'GetQuotes') return page(records.quotes);
        if (action === 'GetAwards') return page(records.awards);
        if (action === 'GetComparison') return ok(records.quotes.filter((row) => row.lineId === id).slice(-1));
        if (action === 'GetDashboard') {
            const published = records.inquiries[0];
            const pending =
                published && !records.awards.length && (!isSupplier || !records.quotes.length)
                    ? [
                          {
                              ...published,
                              inquiryId: published.id,
                              productName: published.lines[0].productName,
                              quoted: records.quotes.length > 0,
                          },
                      ]
                    : [];
            return ok({
                waiting: pending.length,
                quoted: records.quotes.length,
                awarded: records.awards.length,
                closed: 0,
                pending,
                trend: [{ date: '12-01', inquiries: records.inquiries.length, offers: records.quotes.length }],
            });
        }
        if (action === 'Create' || action === 'Update') {
            const issued = {
                ...body,
                id: inquiry?.id ?? records.inquiries.length + 1,
                number: inquiry?.number ?? 'RFQ-DEMO-' + (records.inquiries.length + 1),
                version: 'b6f35cc2-2c40-47b6-8350-f8d5f13a8701',
                issuedAt: new Date().toISOString(),
                attachments: [],
                lines: body.lines.map((line, index) => ({
                    ...line,
                    id: (records.inquiries.length + 1) * 100 + index,
                    productName: '钢板',
                    material: 'Q355B',
                    specification: '100 × 200',
                    unit: '件',
                    awarded: false,
                    invitations: [{ supplierId: 1, supplierName: '演示厂商', quote: null }],
                })),
            };
            if (action === 'Update') records.inquiries = records.inquiries.map((row) => (row.id === id ? issued : row));
            else records.inquiries.push(issued);
            records.changes.push({ id: records.changes.length + 1, inquiryId: issued.id,
                action: action === 'Update' ? '修改' : '发起', actorName: 'Admin User', at: new Date().toISOString(),
                snapshotJson: JSON.stringify({ Title: issued.title, ClosesAt: issued.closesAt, SealedBids: issued.sealedBids,
                    RequiresInvoice: issued.requiresInvoice, DeliveryAddress: issued.deliveryAddress, Notes: issued.notes,
                    Lines: issued.lines.map((line) => ({ ProductName: line.productName, Quantity: line.quantity,
                        Unit: line.unit, Suppliers: line.invitations.map((invite) => invite.supplierName) })), Attachments: [] }) });
            await pm.state.set(key, records);
            return ok(issued);
        }
        if (action === 'Submit') {
            const line = byLine.lines.find((row) => row.id === id);
            const quote = {
                ...body,
                id: records.quotes.length + 1,
                inquiryId: byLine.id,
                inquiryNumber: byLine.number,
                supplierName: '演示厂商',
                supplierId: 1,
                productName: line.productName,
                version: body.expectedVersion + 1,
                attachments: [],
                deliveredTotal: 226,
                isLowest: true,
                submittedByName: 'Demo Supplier',
                submittedAt: new Date().toISOString(),
            };
            records.quotes.push(quote);
            line.invitations[0].quote = quote;
            await pm.state.set(key, records);
            return ok(quote);
        }
        if (action === 'Award') {
            const quote = records.quotes.find((row) => row.id === body.quoteRevisionId);
            const issued = records.inquiries.find((row) => row.id === quote.inquiryId);
            const line = issued.lines.find((row) => row.id === quote.lineId);
            const decision = {
                id: records.awards.length + 1,
                lineId: line.id,
                reason: body.reason,
                awardedAt: new Date().toISOString(),
            };
            line.awarded = true;
            line.award = decision;
            records.awards.push({ ...quote, decision });
            await pm.state.set(key, records);
            return ok(decision);
        }
        if (action === 'ConfirmAward') {
            const award = records.awards.find((row) => row.decision.id === id);
            award.decision.acceptedAt = new Date().toISOString();
            records.inquiries
                .find((row) => row.id === award.inquiryId)
                .lines.find((row) => row.id === award.lineId).award = award.decision;
            await pm.state.set(key, records);
            return ok(award.decision);
        }
        return send(501, { error: 'Not implemented' });
    }
    const match = url.pathname.match(/^\/api\/services\/app\/(User|Role|Tenant|Product|Supplier)\/(\w+)$/);
    if (!match) return send(501, { error: 'Not implemented' });
    const [, entity, action] = match,
        key = 'customerbot.' + entity;
    let items = (await pm.state.get(key)) || seed[entity];
    if (action === 'GetAll') {
        let results = items.filter(
            (x) =>
                !url.searchParams.get('Keyword') ||
                JSON.stringify(x).toLowerCase().includes(url.searchParams.get('Keyword').toLowerCase())
        );
        if (url.searchParams.has('IsActive'))
            results = results.filter((x) => x.isActive === (url.searchParams.get('IsActive') === 'true'));
        return ok({
            items: results.slice(
                Number(url.searchParams.get('SkipCount') || 0),
                Number(url.searchParams.get('SkipCount') || 0) + Number(url.searchParams.get('MaxResultCount') || 10)
            ),
            totalCount: results.length,
        });
    }
    if (action === 'GetRoles') return ok({ items: seed.Role });
    if (action === 'GetAllPermissions') return ok({ items: [{ name: 'Pages.Users', displayName: 'Users' }] });
    if (action === 'GetRoleForEdit')
        return ok({
            role: items.find((x) => x.id === Number(url.searchParams.get('Id'))),
            permissions: [{ name: 'Pages.Users', displayName: 'Users' }],
            grantedPermissionNames: ['Pages.Users'],
        });
    if (action === 'Get') return ok(items.find((x) => x.id === Number(url.searchParams.get('Id'))));
    if (action === 'Create') {
        const { account, ...fields } = body;
        const item = { ...fields, id: Date.now() };
        if (entity === 'Supplier' && account) {
            item.accountLinked = true;
            item.accountUserName = account.userName;
            item.activationPending = !account.useExisting;
        }
        if (entity === 'User') item.fullName = item.name;
        items.push(item);
        await pm.state.set(key, items);
        if (item.activationPending) {
            await pm.state.set('customerbot.pendingActivation', true);
            return ok({ ...item, activationToken, activationTenantId: null });
        }
        return ok(item);
    }
    if (action === 'Update') {
        items = items.map((x) =>
            x.id === body.id ? { ...x, ...body, ...(entity === 'User' ? { fullName: body.name } : {}) } : x
        );
        await pm.state.set(key, items);
        return ok(body);
    }
    if (action === 'Delete') {
        items = items.filter((x) => x.id !== Number(url.searchParams.get('Id')));
        await pm.state.set(key, items);
        return ok(null);
    }
    if (action === 'ResetPassword')
        return body.adminPassword && body.newPassword && body.userId
            ? ok(true)
            : send(400, { success: false, error: { message: 'Missing reset fields' } });
    if (action === 'ChangePassword' || action === 'ChangeLanguage') return ok(true);
    return send(501, { error: 'Not implemented' });
}).listen(process.env.PORT || 4500);
