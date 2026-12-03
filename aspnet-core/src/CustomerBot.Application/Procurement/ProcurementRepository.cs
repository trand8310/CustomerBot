using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Abp.Dependency;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Runtime.Session;

namespace CustomerBot.Procurement;

public class ProcurementRepository : ITransientDependency
{
    private readonly IProcurementNumberSequence _sequence;
    private readonly IAbpSession _session;

    public ProcurementRepository(IAbpSession session, IProcurementNumberSequence sequence, IRepository<PurchaseInquiry> inquiries,
        IRepository<PurchaseInquiryLine> lines, IRepository<PurchaseInquiryInvitation> invitations,
        IRepository<SupplierQuote> quotes, IRepository<SupplierQuoteRevision> revisions,
        IRepository<PurchaseAward> awards, IRepository<ProcurementAttachment> attachments,
        IRepository<PurchaseInquiryChange> changes)
    {
        _sequence = sequence;
        _session = session;
        Inquiries = inquiries;
        Lines = lines;
        Invitations = invitations;
        Quotes = quotes;
        Revisions = revisions;
        Awards = awards;
        Attachments = attachments;
        Changes = changes;
    }

    public IRepository<PurchaseInquiry> Inquiries { get; }
    public IRepository<PurchaseInquiryLine> Lines { get; }
    public IRepository<PurchaseInquiryInvitation> Invitations { get; }
    public IRepository<SupplierQuote> Quotes { get; }
    public IRepository<SupplierQuoteRevision> Revisions { get; }
    public IRepository<PurchaseAward> Awards { get; }
    public IRepository<ProcurementAttachment> Attachments { get; }
    public IRepository<PurchaseInquiryChange> Changes { get; }

    public async Task<string> NextNumber(string prefix, DateTimeOffset now)
    {
        var date = now.ToOffset(TimeSpan.FromHours(8));
        var series = FormattableString.Invariant($"{prefix}-{date:yyyyMMdd}");
        var sequence = await _sequence.NextAsync(series);
        return FormattableString.Invariant($"{series}-{sequence:D4}");
    }

    public IQueryable<TEntity> ForTenant<TEntity>(IRepository<TEntity> repository)
        where TEntity : class, IEntity<int>, IMayHaveTenant =>
        repository.GetAll().Where(row => row.TenantId == _session.TenantId);

    public IQueryable<PurchaseInquiry> VisibleInquiries(int? supplierId)
    {
        var query = ForTenant(Inquiries);
        if (!supplierId.HasValue) return query;
        var visible = from line in ForTenant(Lines)
                      join invite in ForTenant(Invitations) on line.Id equals invite.LineId
                      where invite.SupplierId == supplierId.Value
                      select line.InquiryId;
        return query.Where(row => visible.Contains(row.Id));
    }

    public IQueryable<QuoteContext> VisibleQuoteHistory(int? supplierId, DateTimeOffset now)
    {
        var query = QuoteHistory();
        return supplierId.HasValue
            ? query.Where(row => row.Invitation.SupplierId == supplierId.Value)
            : query.Where(row => !row.Inquiry.SealedBids || row.Inquiry.ClosedAt != null || row.Inquiry.ClosesAt <= now);
    }

    public IQueryable<PurchaseInquiryInvitation> InquiryInvitations(int inquiryId)
    {
        var lineIds = ForTenant(Lines).Where(row => row.InquiryId == inquiryId).Select(row => row.Id);
        return ForTenant(Invitations).Where(row => lineIds.Contains(row.LineId));
    }

    public Task<bool> HasResponses(int inquiryId)
    {
        var invitations = InquiryInvitations(inquiryId);
        var quotes = ForTenant(Quotes);
        return invitations.AnyAsync(invite => invite.DeclinedAt.HasValue || quotes.Any(row => row.InvitationId == invite.Id));
    }

    public IQueryable<QuoteContext> QuoteHistory() =>
        from revision in ForTenant(Revisions)
        join quote in ForTenant(Quotes) on revision.QuoteId equals quote.Id
        join invite in ForTenant(Invitations) on quote.InvitationId equals invite.Id
        join line in ForTenant(Lines) on invite.LineId equals line.Id
        join inquiry in ForTenant(Inquiries) on line.InquiryId equals inquiry.Id
        select new QuoteContext { Revision = revision, Quote = quote, Invitation = invite, Line = line, Inquiry = inquiry };

    public class QuoteContext
    {
        public SupplierQuoteRevision Revision { get; init; }
        public SupplierQuote Quote { get; init; }
        public PurchaseInquiryInvitation Invitation { get; init; }
        public PurchaseInquiryLine Line { get; init; }
        public PurchaseInquiry Inquiry { get; init; }
    }
}
