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
    const cultureCookie = (req.headers.cookie || '').split(';').map((item) => item.trim()).find((item) => item.startsWith('Abp.Localization.CultureName='))?.slice('Abp.Localization.CultureName='.length);
    const cultureHeader = req.headers['.aspnetcore.culture'];
    const cultureParts = new URLSearchParams((typeof cultureHeader === 'string' ? cultureHeader : '').replaceAll('|', '&'));
    const headerCulture = cultureParts.get('uic') || cultureParts.get('c') || undefined;
    const currentCulture = (cultureCookie ? decodeURIComponent(cultureCookie) : headerCulture) || 'en';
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
    const supplierToken = 'mock.' + Buffer.from(JSON.stringify({ role: 'Supplier' })).toString('base64url') + '.mock';
    const isSupplier = req.headers.authorization === 'Bearer ' + supplierToken;
    const identity = `${req.headers['abp.tenantid'] || 'host'}.${isSupplier ? 2 : 1}`;
    const themeKey = 'customerbot.theme.' + identity;
    const gravatarKey = 'customerbot.gravatar.' + identity;
    if (url.pathname === '/AbpUserConfiguration/GetAll')
        return ok({
            setting: { values: { 'App.UiTheme': (req.headers.authorization && (await pm.state.get(themeKey))) || 'red' } },
            auth: {
                grantedPermissions: isSupplier ? {} : {
                    'Pages.Administration.Users': true,
                    'Pages.Administration.Roles': true,
                    'Pages.Tenants': true,
                    'Pages.Administration.Products': true,
                    'Pages.Administration.Suppliers': true,
                    'Pages.Administration.PurchaseInquiries': true,
                },
            },
            multiTenancy: { isEnabled: true },
            localization: {
                sources: { CustomerBot: {} },
                languages: [
                    { name: 'zh-CN', displayName: '简体中文', icon: 'famfamfam-flags cn' },
                    { name: 'zh-TW', displayName: '繁體中文', icon: 'famfamfam-flags tw' },
                    { name: 'en', displayName: 'English', icon: 'famfamfam-flags us' },
                    { name: 'ja', displayName: '日本語', icon: 'famfamfam-flags jp' },
                    { name: 'ko', displayName: '한국어', icon: 'famfamfam-flags kr' },
                ],
                currentLanguage: { name: currentCulture },
            },
        });
    if (url.pathname === '/api/services/app/Configuration/ChangeUiTheme' && req.method === 'POST') {
        if (!req.headers.authorization) return send(401, { success: false });
        if (typeof body.theme !== 'string' || !body.theme.trim() || body.theme.length > 32)
            return send(400, { success: false, error: { message: 'Invalid theme.' } });
        await pm.state.set(themeKey, body.theme);
        return ok(null);
    }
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
                ? { id: 2, userName: 'procurement-supplier', name: 'Demo Supplier', emailAddress: 'supplier@example.com', allowGravatar: false, useGravatar: false }
                : req.headers.authorization
                  ? { id: 1, userName: 'admin', name: 'Admin User', emailAddress: 'admin@example.com', allowGravatar: true, useGravatar: !!(await pm.state.get(gravatarKey)) }
                  : null,
            tenant: req.headers['abp.tenantid'] ? { id: 1, tenancyName: 'Default', name: 'Default' } : null,
        });
    if (url.pathname === '/api/services/app/Session/ChangeGravatarPreference' && req.method === 'POST') {
        if (!req.headers.authorization) return send(401, { success: false });
        if (typeof body.useGravatar !== 'boolean' || (isSupplier && body.useGravatar))
            return send(400, { success: false, error: { message: 'Invalid avatar preference.' } });
        await pm.state.set(gravatarKey, body.useGravatar);
        return ok(null);
    }
    if (url.pathname.startsWith('/api/services/app/NotificationPreferences/')) {
        if (!req.headers.authorization) return send(401, { success: false });
        const key = 'customerbot.notifications.' + identity;
        const names = isSupplier ? [] : ['App.NewUserRegistered', 'App.NewTenantRegistered'];
        const settings = (await pm.state.get(key)) || {
            receiveNotifications: true,
            notifications: names.map((name) => ({ name, displayName: name, description: null, isSubscribed: false })),
        };
        if (url.pathname.endsWith('/GetSettings') && req.method === 'GET') return ok(settings);
        if (url.pathname.endsWith('/SaveSettings') && req.method === 'POST') {
            const changes = body.notifications ?? [];
            const allowed = new Set(names);
            if ((body.receiveNotifications != null && typeof body.receiveNotifications !== 'boolean') ||
                !Array.isArray(changes) || changes.some((item) => typeof item?.isSubscribed !== 'boolean' || !allowed.delete(item.name)))
                return send(400, { success: false, error: { message: 'Invalid subscription.' } });
            settings.receiveNotifications = body.receiveNotifications ?? settings.receiveNotifications;
            for (const item of changes)
                settings.notifications.find((entry) => entry.name === item.name).isSubscribed = item.isSubscribed;
            await pm.state.set(key, settings);
            return ok(null);
        }
        return send(404, { success: false });
    }
    if (url.pathname === '/api/services/app/Account/IsTenantAvailable')
        return ok(body.tenancyName === 'Default' ? { state: 1, tenantId: 1 } : { state: 3 });
    if (url.pathname === '/api/services/app/Account/ChangePassword' && req.method === 'POST') {
        if (!req.headers.authorization) return send(401, { success: false });
        return body.currentPassword === 'password' && body.newPassword
            ? ok(true)
            : send(400, { success: false, error: { message: 'Incorrect password.' } });
    }
    if (url.pathname === '/api/services/app/Session/ChangeLanguage' && req.method === 'POST') return ok(true);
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
    if (url.pathname === '/api/services/app/Chat/GetUserChatFriendsWithSettings')
        return ok({ friends: [], currentUserProfilePictureContent: null, serverTime: new Date().toISOString() });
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
        function nextNumber(prefix) {
            const day = new Date(Date.now() + 8 * 3600000).toISOString().slice(0, 10).replaceAll('-', '');
            const series = prefix + '-' + day;
            records.sequences ||= {};
            const next = (records.sequences[series] || 0) + 1;
            records.sequences[series] = next;
            return series + '-' + String(next).padStart(4, '0');
        }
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
        if (action === 'GetAll') return page(records.inquiries);
        if (action === 'GetInvitations') {
            const invitations = records.inquiries.map(row => {
                const mine = row.lines.flatMap(line => line.invitations.filter(invite => invite.supplierId === 1));
                return { ...row, invitedLineCount: mine.length, quotedLineCount: mine.filter(invite => invite.quote && !invite.quote.isWithdrawn).length };
            });
            return page(invitations.filter(row => row.invitedLineCount));
        }
        if (action === 'GetChanges') return ok(records.changes.filter((row) => row.inquiryId === id).reverse());
        if (action === 'GetQuoteSheet') {
            const selected = records.quotes.find(row => row.id === id);
            return ok(selected ? records.quotes.filter(row => row.quoteNumber === selected.quoteNumber && row.version === selected.version && row.inquiryId === selected.inquiryId && row.supplierId === selected.supplierId) : []);
        }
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
                number: inquiry?.number ?? nextNumber('RFQ'),
                revision: inquiry ? (inquiry.revision || 1) + 1 : 1,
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
        if (action === 'Submit' || action === 'SubmitSheet') {
            const inputs = action === 'Submit' ? [body] : body.lines;
            const sheet = records.inquiries.find(row => row.lines.some(line => line.id === inputs[0]?.lineId));
            const lines = inputs.map(input => sheet?.lines.find(line => line.id === input.lineId));
            if (!inputs.length || new Set(inputs.map(input => input.lineId)).size !== inputs.length ||
                lines.some((line, i) => !line || line.awarded || line.invitations[0].declinedAt ||
                    (line.invitations[0].quote?.version ?? 0) !== inputs[i].expectedVersion))
                return send(400, {success: false, error: {message: '报价明细已变更'}});
            const existing = lines.slice().sort((a,b) => a.id - b.id).find(line => line.invitations[0].quote)?.invitations[0].quote;
            const number = existing?.quoteNumber || nextNumber('QUO');
            const version = 1 + Math.max(0, ...inputs.map(input => input.expectedVersion),
                ...records.quotes.filter(q => q.quoteNumber === number).map(q => q.version));
            const result = inputs.map((input, index) => {
                const line = lines[index];
                const quote = {
                    ...input, id: records.quotes.length + 1, inquiryId: sheet.id, inquiryNumber: sheet.number,
                    quoteNumber: number, version, supplierName: '演示厂商', supplierId: 1,
                    productName: line.productName, attachments: [], deliveredTotal: 226,
                    isLowest: true, submittedByName: 'Demo Supplier', submittedAt: new Date().toISOString()
                };
                records.quotes.push(quote);
                line.invitations[0].quote = quote;
                return quote;
            });
            await pm.state.set(key, records);
            return ok(action === 'Submit' ? result[0] : result);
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
    if (action === 'GetAllPermissions') return ok({ items: [{ name: 'Pages.Administration.Users', displayName: 'Users' }] });
    if (action === 'GetRoleForEdit')
        return ok({
            role: items.find((x) => x.id === Number(url.searchParams.get('Id'))),
            permissions: [{ name: 'Pages.Administration.Users', displayName: 'Users' }],
            grantedPermissionNames: ['Pages.Administration.Users'],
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
