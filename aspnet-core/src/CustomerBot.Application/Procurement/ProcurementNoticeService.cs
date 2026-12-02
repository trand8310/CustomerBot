using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Notifications;
using Abp.Runtime.Session;
using CustomerBot.Authorization.Users;
using CustomerBot.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

public class ProcurementNoticeService : ITransientDependency
{
    private readonly INotificationPublisher _publisher;
    private readonly IAbpSession _session;
    private readonly IRepository<User, long> _users;
    private readonly IRepository<Supplier> _suppliers;
    private readonly IRepository<SupplierMember> _members;

    public ProcurementNoticeService(INotificationPublisher publisher, IAbpSession session,
        IRepository<User, long> users, IRepository<Supplier> suppliers, IRepository<SupplierMember> members)
    {
        _publisher = publisher;
        _session = session;
        _users = users;
        _suppliers = suppliers;
        _members = members;
    }

    public async Task Suppliers(IEnumerable<int> supplierIds, string message, int inquiryId, bool listOnly = false)
        => await SuppliersForTenant(_session.TenantId, supplierIds, message, inquiryId, listOnly);

    public async Task SuppliersForTenant(int? tenantId, IEnumerable<int> supplierIds, string message, int inquiryId,
        bool listOnly = false)
    {
        var ids = supplierIds.Distinct().ToArray();
        if (ids.Length == 0) return;
        var parents = await _suppliers.GetAll().Where(row => row.TenantId == tenantId &&
            ids.Contains(row.Id) && row.AccountUserId.HasValue).Select(row => row.AccountUserId.Value).ToListAsync();
        var members = await _members.GetAll().Where(row => row.TenantId == tenantId &&
            ids.Contains(row.SupplierId) && row.CanQuote).Select(row => row.UserId).ToListAsync();
        await Publish(tenantId, parents.Concat(members), message,
            listOnly ? "/app/supplier-inquiries" : $"/app/supplier-inquiries?id={inquiryId}");
    }

    public Task Buyer(PurchaseInquiry inquiry, string message) => inquiry.CreatorUserId.HasValue
        ? Publish(_session.TenantId, [inquiry.CreatorUserId.Value], message, $"/app/purchase-inquiries?id={inquiry.Id}")
        : Task.CompletedTask;

    private async Task Publish(int? tenantId, IEnumerable<long> ids, string message, string path)
    {
        var requested = ids.Distinct().Where(id => id != _session.UserId).ToArray();
        if (requested.Length == 0) return;
        var active = await _users.GetAll().Where(row => row.TenantId == tenantId &&
            row.IsActive && requested.Contains(row.Id)).Select(row => row.Id).ToArrayAsync();
        if (active.Length == 0) return;
        var data = new MessageNotificationData(message);
        data.Properties["Path"] = path;
        await _publisher.PublishAsync("App.Procurement", data, severity: NotificationSeverity.Info,
            userIds: active.Select(id => new UserIdentifier(tenantId, id)).ToArray());
    }
}
