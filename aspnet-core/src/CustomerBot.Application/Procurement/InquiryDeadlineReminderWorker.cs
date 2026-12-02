using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Threading.BackgroundWorkers;
using Abp.Threading.Timers;
using Abp.Domain.Uow;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

public class InquiryDeadlineReminderWorker : AsyncPeriodicBackgroundWorkerBase, ISingletonDependency
{
    private readonly IRepository<PurchaseInquiry> _inquiries;
    private readonly IRepository<PurchaseInquiryLine> _lines;
    private readonly IRepository<PurchaseInquiryInvitation> _invitations;
    private readonly IRepository<SupplierQuote> _quotes;
    private readonly IRepository<SupplierQuoteRevision> _revisions;
    private readonly ProcurementNoticeService _notices;

    public InquiryDeadlineReminderWorker(AbpAsyncTimer timer, IRepository<PurchaseInquiry> inquiries,
        IRepository<PurchaseInquiryLine> lines, IRepository<PurchaseInquiryInvitation> invitations,
        IRepository<SupplierQuote> quotes, IRepository<SupplierQuoteRevision> revisions,
        ProcurementNoticeService notices) : base(timer)
    {
        Timer.Period = 5 * 60 * 1000;
        Timer.RunOnStart = true;
        _inquiries = inquiries;
        _lines = lines;
        _invitations = invitations;
        _quotes = quotes;
        _revisions = revisions;
        _notices = notices;
    }

    protected override async Task DoWorkAsync()
    {
        using var uow = UnitOfWorkManager.Begin();
        using (CurrentUnitOfWork.DisableFilter(AbpDataFilters.MayHaveTenant, AbpDataFilters.MustHaveTenant))
        {
            var now = DateTimeOffset.UtcNow;
            var tomorrow = now.AddHours(24);
            var due = await (from invite in _invitations.GetAll()
                             join line in _lines.GetAll() on invite.LineId equals line.Id
                             join inquiry in _inquiries.GetAll() on line.InquiryId equals inquiry.Id
                             where invite.DeadlineReminderSentAt == null && invite.DeclinedAt == null &&
                                 inquiry.ClosedAt == null && inquiry.VoidedAt == null &&
                                 inquiry.ClosesAt > now && inquiry.ClosesAt <= tomorrow &&
                                 !_quotes.GetAll().Any(quote => quote.InvitationId == invite.Id &&
                                     _revisions.GetAll().Any(revision => revision.QuoteId == quote.Id &&
                                         revision.Version == quote.CurrentVersion && !revision.IsWithdrawn))
                             orderby inquiry.ClosesAt, invite.Id
                             select new { invite, line, inquiry }).Take(100).ToListAsync();
            foreach (var row in due)
            {
                row.invite.DeadlineReminderSentAt = now;
                await _notices.SuppliersForTenant(row.inquiry.TenantId, [row.invite.SupplierId],
                    $"询价 {row.inquiry.Number} 的 {row.line.ProductName} 将在 24 小时内截止，请及时报价", row.inquiry.Id);
            }
            await uow.CompleteAsync();
        }
    }

    public Task RunOnce() => DoWorkAsync();
}
