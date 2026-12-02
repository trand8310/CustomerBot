using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Dependency;
using Abp.Domain.Repositories;
using CustomerBot.Authorization.Users;
using CustomerBot.Procurement.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

public class ProcurementReports : ITransientDependency
{
    private readonly ProcurementRepository _data;
    private readonly IRepository<User, long> _users;

    public ProcurementReports(ProcurementRepository data, IRepository<User, long> users)
    {
        _data = data;
        _users = users;
    }

    public async Task<PagedResultDto<AwardArchiveDto>> Awards(QuoteSearchInput input)
    {
        var query = from quote in _data.QuoteHistory()
                    join award in _data.ForTenant(_data.Awards) on quote.Revision.Id equals award.QuoteRevisionId
                    select new { award, quote };
        var keyword = input.Keyword?.Trim();
        if (!string.IsNullOrEmpty(keyword))
            query = query.Where(row => row.quote.Inquiry.Number.Contains(keyword) || row.quote.Inquiry.Title.Contains(keyword));
        if (input.LineId.HasValue) query = query.Where(row => row.award.LineId == input.LineId.Value);
        if (input.SupplierId.HasValue) query = query.Where(row => row.quote.Invitation.SupplierId == input.SupplierId.Value);
        var count = await query.CountAsync();
        var rows = await query.OrderByDescending(row => row.award.Id).Skip(input.SkipCount).Take(input.MaxResultCount).ToListAsync();
        var userIds = rows.Select(row => row.award.AwardedByUserId).Distinct().ToArray();
        var names = await _users.GetAll().Where(user => userIds.Contains(user.Id)).ToDictionaryAsync(user => user.Id);
        return new PagedResultDto<AwardArchiveDto>(count, rows.Select(row => new AwardArchiveDto
        {
            InquiryId = row.quote.Inquiry.Id, InquiryNumber = row.quote.Inquiry.Number, ProductName = row.quote.Line.ProductName,
            SupplierName = row.quote.Invitation.SupplierName, AwardedByName = names.GetValueOrDefault(row.award.AwardedByUserId)?.GetDisplayName(),
            Version = row.quote.Revision.Version, Scope = row.quote.Revision.Scope,
            DeliveredTotal = ProcurementReadModel.DeliveredTotal(row.quote.Line, row.quote.Revision),
            Decision = ProcurementReadModel.ToAward(row.award, row.quote.Invitation.SupplierId)
        }).ToList());
    }

    public async Task<ProcurementDashboardDto> Dashboard(int? supplierId = null)
    {
        var now = DateTimeOffset.UtcNow;
        var inquiries = _data.VisibleInquiries(supplierId);
        var revisions = _data.VisibleQuoteHistory(supplierId, now);
        var current = revisions.Where(row => row.Revision.Version == row.Quote.CurrentVersion && !row.Revision.IsWithdrawn);
        var awards = _data.ForTenant(_data.Awards);
        var invitations = _data.ForTenant(_data.Invitations);
        var lines = _data.ForTenant(_data.Lines);
        if (supplierId.HasValue) lines = lines.Where(row => invitations.Any(invite =>
            invite.LineId == row.Id && invite.SupplierId == supplierId.Value));
        var query = from line in lines
                    join inquiry in inquiries on line.InquiryId equals inquiry.Id
                    select new
                    {
                        line, inquiry,
                        Awarded = awards.Any(award => award.LineId == line.Id),
                        Quoted = current.Any(row => row.Line.Id == line.Id),
                        Closed = inquiry.VoidedAt != null || (supplierId.HasValue && invitations.Any(invite => invite.LineId == line.Id &&
                                invite.SupplierId == supplierId.Value && invite.DeclinedAt.HasValue)) ||
                            ((inquiry.ClosedAt != null || inquiry.ClosesAt <= now) && !current.Any(row => row.Line.Id == line.Id))
                    };
        var waiting = await query.CountAsync(row => !row.Awarded && !row.Closed && !row.Quoted);
        var awarded = await query.CountAsync(row => row.Awarded);
        var closed = await query.CountAsync(row => !row.Awarded && row.Closed);
        var quoted = await query.CountAsync(row => !row.Awarded && !row.Closed && row.Quoted);
        var pending = await query.Where(row => !row.Awarded && !row.Closed && (!supplierId.HasValue || !row.Quoted))
            .OrderByDescending(row => row.inquiry.Id).ThenBy(row => row.line.Id).Take(6)
            .Select(row => new DashboardInquiryDto
            {
                InquiryId = row.inquiry.Id, Number = row.inquiry.Number, Title = row.inquiry.Title,
                ProductName = row.line.ProductName, IssuedAt = row.inquiry.CreationTime, ClosesAt = row.inquiry.ClosesAt,
                RequiredDeliveryDate = row.line.RequiredDeliveryDate, Quoted = row.Quoted
            }).ToListAsync();

        var china = TimeSpan.FromHours(8);
        var firstDay = new DateTimeOffset(now.ToOffset(china).Date.AddDays(-6), china);
        var issuedDates = await inquiries.Where(row => row.CreationTime >= firstDay.LocalDateTime)
            .Select(row => row.CreationTime).ToListAsync();
        var quotedDates = await revisions.Where(row => !row.Revision.IsWithdrawn && row.Revision.SubmittedAt >= firstDay)
            .Select(row => row.Revision.SubmittedAt).ToListAsync();
        var issuedByDay = issuedDates.ToLookup(date => new DateTimeOffset(date).ToOffset(china).Date);
        var quotedByDay = quotedDates.ToLookup(date => date.ToOffset(china).Date);

        return new ProcurementDashboardDto
        {
            Waiting = waiting, Quoted = quoted,
            Awarded = awarded, Closed = closed,
            Pending = pending,
            Trend = Enumerable.Range(0, 7).Select(offset =>
            {
                var day = firstDay.Date.AddDays(offset);
                return new DashboardDayDto
                {
                    Date = day.ToString("MM-dd", CultureInfo.InvariantCulture),
                    Inquiries = issuedByDay[day].Count(), Offers = quotedByDay[day].Count()
                };
            }).ToList()
        };
    }
}
