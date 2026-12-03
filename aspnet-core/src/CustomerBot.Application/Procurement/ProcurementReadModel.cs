using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Dependency;
using Abp.Domain.Entities;
using CustomerBot.Procurement.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

public class ProcurementReadModel : ITransientDependency
{
    private readonly ProcurementRepository _data;

    public ProcurementReadModel(ProcurementRepository data)
    {
        _data = data;
    }

    public async Task<PagedResultDto<PurchaseInquiryDto>> List(InquirySearchInput input, int? supplierId = null)
    {
        var query = _data.VisibleInquiries(supplierId);
        var keyword = input.Keyword?.Trim();
        if (!string.IsNullOrEmpty(keyword))
            query = query.Where(row => row.Number.Contains(keyword) || row.Title.Contains(keyword));
        if (input.Open.HasValue)
        {
            var now = DateTimeOffset.UtcNow;
            query = input.Open.Value ? query.Where(row => row.ClosedAt == null && row.VoidedAt == null && row.ClosesAt > now)
                : query.Where(row => row.ClosedAt != null || row.VoidedAt != null || row.ClosesAt <= now);
        }
        var total = await query.CountAsync();
        var edits = _data.ForTenant(_data.Changes).Where(change => change.Action == "修改");
        var page = await query.OrderByDescending(row => row.Id).Skip(input.SkipCount).Take(input.MaxResultCount)
            .Select(row => new { Inquiry = row, Revision = 1 + edits.Count(change => change.InquiryId == row.Id) })
            .ToListAsync();
        var items = page.Select(row => ToInquiry(row.Inquiry, row.Revision)).ToList();
        if (supplierId.HasValue && items.Count > 0)
        {
            var ids = items.Select(item => item.Id).ToArray();
            var quotedInvitations = _data.QuoteHistory()
                .Where(row => row.Invitation.SupplierId == supplierId.Value &&
                    row.Revision.Version == row.Quote.CurrentVersion && !row.Revision.IsWithdrawn)
                .Select(row => row.Invitation.Id);
            var invitations = await (from invite in _data.ForTenant(_data.Invitations)
                                     join line in _data.ForTenant(_data.Lines) on invite.LineId equals line.Id
                                     where invite.SupplierId == supplierId.Value && ids.Contains(line.InquiryId)
                                     select new { line.InquiryId, Quoted = quotedInvitations.Contains(invite.Id) })
                                    .ToListAsync();
            var pending = await (from award in _data.ForTenant(_data.Awards)
                                 join quote in _data.QuoteHistory() on award.QuoteRevisionId equals quote.Revision.Id
                                 where award.AcceptedAt == null && quote.Invitation.SupplierId == supplierId.Value &&
                                       ids.Contains(quote.Inquiry.Id)
                                 select quote.Inquiry.Id).ToListAsync();
            var pendingByInquiry = pending.ToLookup(inquiryId => inquiryId);
            var byInquiry = invitations.ToLookup(row => row.InquiryId);
            foreach (var item in items)
            {
                item.PendingAcceptanceCount = pendingByInquiry[item.Id].Count();
                item.InvitedLineCount = byInquiry[item.Id].Count();
                item.QuotedLineCount = byInquiry[item.Id].Count(row => row.Quoted);
            }
        }
        return new PagedResultDto<PurchaseInquiryDto>(total, items);
    }

    public async Task<PurchaseInquiryDto> Get(int id, int? supplierId = null)
    {
        var inquiry = await _data.ForTenant(_data.Inquiries).FirstOrDefaultAsync(row => row.Id == id)
            ?? throw new EntityNotFoundException(typeof(PurchaseInquiry), id);
        var visibleInvitations = _data.ForTenant(_data.Invitations);
        if (supplierId.HasValue)
            visibleInvitations = visibleInvitations.Where(row => row.SupplierId == supplierId.Value);

        var linesQuery = _data.ForTenant(_data.Lines).Where(row => row.InquiryId == id);
        if (supplierId.HasValue)
            linesQuery = linesQuery.Where(row => visibleInvitations.Any(invite => invite.LineId == row.Id));
        var lines = await linesQuery.OrderBy(row => row.Id).ToListAsync();
        if (supplierId.HasValue && lines.Count == 0)
            throw new EntityNotFoundException(typeof(PurchaseInquiry), id);

        var lineIds = lines.Select(row => row.Id).ToArray();
        var invitations = (await visibleInvitations.Where(row => lineIds.Contains(row.LineId))
            .OrderBy(row => row.Id).ToListAsync()).ToLookup(row => row.LineId);
        var versions = _data.QuoteHistory().Where(row => row.Inquiry.Id == id);
        var current = versions.Where(row => row.Revision.Version == row.Quote.CurrentVersion);
        if (supplierId.HasValue)
            current = current.Where(row => row.Invitation.SupplierId == supplierId.Value);

        var canViewQuotes = supplierId.HasValue || inquiry.CanRevealQuotes(DateTimeOffset.UtcNow);
        var currentByInvitation = new Dictionary<int, QuoteDto>();
        if (canViewQuotes)
        {
            var visible = await current.ToListAsync();
            var quoteFiles = await QuoteFiles(visible.Select(row => row.Revision.Id).ToArray());
            foreach (var row in visible)
            {
                var dto = ToQuote(row);
                dto.Attachments = quoteFiles[row.Revision.Id].ToList();
                currentByInvitation.Add(row.Invitation.Id, dto);
            }
        }
        var decisions = await _data.ForTenant(_data.Awards).Where(row => lineIds.Contains(row.LineId)).ToListAsync();
        var decisionIds = decisions.Select(row => row.QuoteRevisionId).ToArray();
        var winners = await versions.Where(row => decisionIds.Contains(row.Revision.Id))
            .ToDictionaryAsync(row => row.Revision.Id, row => row.Invitation.SupplierId);
        var awards = decisions.ToDictionary(row => row.LineId);

        var editCount = await _data.ForTenant(_data.Changes)
            .CountAsync(change => change.InquiryId == id && change.Action == "修改");
        var result = ToInquiry(inquiry, 1 + editCount);
        result.Attachments = await _data.ForTenant(_data.Attachments).Where(row => row.InquiryId == id)
            .Select(row => new AttachmentDto { Id = row.Id, FileName = row.FileName }).ToListAsync();
        if (!supplierId.HasValue)
        {
            var open = inquiry.IsOpen(DateTimeOffset.UtcNow);
            var active = !inquiry.VoidedAt.HasValue;
            var hasResponses = decisions.Count > 0 || (active && await _data.HasResponses(inquiry.Id));
            result.Version = inquiry.WriteStamp;
            result.CanEdit = open && !hasResponses;
            result.CanDelete = active && !hasResponses;
            result.CanClose = open;
            result.CanVoid = active && decisions.Count == 0;
        }
        result.Lines = lines.Select(line =>
        {
            awards.TryGetValue(line.Id, out var award);
            var canSeeAward = award != null && winners.TryGetValue(award.QuoteRevisionId, out var winnerId) &&
                (!supplierId.HasValue || winnerId == supplierId.Value);
            return new InquiryLineDto
            {
                Id = line.Id, ProductId = line.ProductId, ProductName = line.ProductName, Material = line.Material,
                Specification = line.Specification, Drawing = line.Drawing, Unit = line.Unit, KgPerPiece = line.KgPerPiece,
                Quantity = line.Quantity, RequiredDeliveryDate = line.RequiredDeliveryDate, Awarded = award != null,
                Award = canSeeAward ? ToAward(award, winners[award.QuoteRevisionId]) : null,
                Invitations = invitations[line.Id].Select(row => new InvitationDto
                {
                    SupplierId = row.SupplierId, SupplierName = row.SupplierName, DeclinedAt = row.DeclinedAt,
                    Quote = currentByInvitation.GetValueOrDefault(row.Id)
                }).ToList()
            };
        }).ToList();
        return result;
    }

    public async Task<PagedResultDto<QuoteDto>> History(InquirySearchInput input, int? supplierId = null)
    {
        var query = _data.VisibleQuoteHistory(supplierId, DateTimeOffset.UtcNow);
        if (input is QuoteSearchInput filter)
        {
            if (filter.LineId.HasValue) query = query.Where(row => row.Line.Id == filter.LineId.Value);
            if (filter.SupplierId.HasValue) query = query.Where(row => row.Invitation.SupplierId == filter.SupplierId.Value);
        }
        var keyword = input.Keyword?.Trim();
        if (!string.IsNullOrEmpty(keyword))
            query = query.Where(row => (row.Revision.QuoteNumber ?? row.Quote.Number).Contains(keyword) || row.Inquiry.Number.Contains(keyword) || row.Inquiry.Title.Contains(keyword));
        if (input.Open.HasValue)
        {
            var now = DateTimeOffset.UtcNow;
            query = input.Open.Value ? query.Where(row => row.Inquiry.ClosedAt == null && row.Inquiry.VoidedAt == null && row.Inquiry.ClosesAt > now)
                : query.Where(row => row.Inquiry.ClosedAt != null || row.Inquiry.VoidedAt != null || row.Inquiry.ClosesAt <= now);
        }
        var count = await query.CountAsync();
        var page = await query.OrderByDescending(row => row.Revision.Id).Skip(input.SkipCount).Take(input.MaxResultCount).ToListAsync();
        var ids = page.Select(row => row.Revision.Id).ToArray();
        var files = await QuoteFiles(ids);

        return new PagedResultDto<QuoteDto>(count, page.Select(row =>
        {
            var dto = ToQuote(row);
            dto.Attachments = files[row.Revision.Id].ToList();
            return dto;
        }).ToList());
    }

    public async Task<List<QuoteDto>> Versions(int revisionId, int? supplierId = null, bool sameSheet = false)
    {
        var visible = _data.VisibleQuoteHistory(supplierId, DateTimeOffset.UtcNow);
        var selected = await visible.FirstOrDefaultAsync(row => row.Revision.Id == revisionId)
            ?? throw new EntityNotFoundException(typeof(SupplierQuoteRevision), revisionId);
        var number = selected.Revision.QuoteNumber ?? selected.Quote.Number;
        var revisions = sameSheet
            ? await visible.Where(row => row.Inquiry.Id == selected.Inquiry.Id &&
                row.Invitation.SupplierId == selected.Invitation.SupplierId && row.Revision.Version == selected.Revision.Version &&
                (row.Revision.QuoteNumber ?? row.Quote.Number) == number).OrderBy(row => row.Line.Id).ToListAsync()
            : await visible.Where(row => row.Quote.Id == selected.Quote.Id)
                .OrderByDescending(row => row.Revision.Version).ToListAsync();
        var files = await QuoteFiles(revisions.Select(row => row.Revision.Id).ToArray());
        return revisions.Select(row =>
        {
            var dto = ToQuote(row);
            dto.Attachments = files[row.Revision.Id].ToList();
            return dto;
        }).ToList();
    }

    private async Task<ILookup<int, AttachmentDto>> QuoteFiles(int[] revisionIds)
    {
        if (revisionIds.Length == 0) return Enumerable.Empty<AttachmentDto>().ToLookup(_ => 0);
        var files = await _data.ForTenant(_data.Attachments)
            .Where(row => row.QuoteRevisionId.HasValue && revisionIds.Contains(row.QuoteRevisionId.Value))
            .Select(row => new { RevisionId = row.QuoteRevisionId.Value, File = new AttachmentDto { Id = row.Id, FileName = row.FileName } })
            .ToListAsync();
        return files.ToLookup(row => row.RevisionId, row => row.File);
    }

    public static QuoteDto ToQuote(ProcurementRepository.QuoteContext row)
    {
        var revision = row.Revision;
        return new QuoteDto
        {
            Id = revision.Id, QuoteNumber = revision.QuoteNumber ?? row.Quote.Number, InquiryId = row.Inquiry.Id, InquiryNumber = row.Inquiry.Number, LineId = row.Line.Id, ProductName = row.Line.ProductName,
            SupplierId = row.Invitation.SupplierId, SupplierName = row.Invitation.SupplierName, Version = revision.Version, IsWithdrawn = revision.IsWithdrawn,
            SubmittedByUserId = revision.SubmittedByUserId, SubmittedByName = revision.SubmittedByName,
            SubmittedAt = revision.SubmittedAt, Unit = revision.Unit, NetPrice = revision.NetPrice, TaxRate = revision.TaxRate,
            Freight = revision.Freight, Scope = revision.Scope, DeliveryDate = revision.DeliveryDate, ValidUntil = revision.ValidUntil,
            Notes = revision.Notes, DeliveredTotal = DeliveredTotal(row.Line, revision)
        };
    }

    public static decimal? DeliveredTotal(PurchaseInquiryLine line, SupplierQuoteRevision revision)
    {
        if (revision.IsWithdrawn) return null;
        decimal? Mass(string unit) => unit switch { "吨" => 1000, "kg" => 1, _ => line.KgPerPiece };
        var quantity = line.Unit == revision.Unit ? line.Quantity : line.Quantity * Mass(line.Unit) / Mass(revision.Unit);
        if (!quantity.HasValue) return null;
        try
        {
            return decimal.Round(quantity.Value * revision.NetPrice * (1 + revision.TaxRate / 100) + revision.Freight,
                2, MidpointRounding.AwayFromZero);
        }
        catch (OverflowException)
        {
            throw new Abp.UI.UserFriendlyException("送达总价超出可计算范围，请核对需求数量与报价。");
        }
    }

    public static AwardDto ToAward(PurchaseAward award, int supplierId) => new()
    {
        Id = award.Id, LineId = award.LineId, QuoteRevisionId = award.QuoteRevisionId, SupplierId = supplierId,
        Reason = award.Reason, AwardedAt = award.AwardedAt, AwardedByUserId = award.AwardedByUserId,
        AcceptedAt = award.AcceptedAt, AcceptedByUserId = award.AcceptedByUserId
    };

    private static PurchaseInquiryDto ToInquiry(PurchaseInquiry inquiry, int revision) => new()
    {
        Id = inquiry.Id, Number = inquiry.Number, Revision = revision, Title = inquiry.Title, IssuedAt = inquiry.CreationTime,
        ClosesAt = inquiry.ClosesAt, ClosedAt = inquiry.ClosedAt, VoidedAt = inquiry.VoidedAt, VoidReason = inquiry.VoidReason,
        SealedBids = inquiry.SealedBids, RequiresInvoice = inquiry.RequiresInvoice,
        DeliveryAddress = inquiry.DeliveryAddress, Notes = inquiry.Notes
    };
}
