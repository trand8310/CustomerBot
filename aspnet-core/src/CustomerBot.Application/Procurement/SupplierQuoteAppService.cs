using System;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Procurement.Dto;
using CustomerBot.Suppliers;
using CustomerBot.Suppliers.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

[AbpAuthorize]
public class SupplierQuoteAppService : ProcurementServiceBase, ISupplierQuoteAppService
{
    private readonly ISupplierMemberAppService _members;
    private readonly ProcurementReports _reports;
    private readonly ProcurementNoticeService _notices;

    public SupplierQuoteAppService(ProcurementRepository data, ProcurementReadModel read,
        ISupplierMemberAppService members, ProcurementReports reports, ProcurementNoticeService notices) : base(data, read)
    {
        _members = members;
        _reports = reports;
        _notices = notices;
    }

    public async Task<PagedResultDto<PurchaseInquiryDto>> GetInvitations(InquirySearchInput input) =>
        await Read.List(input, (await RequireAccess()).SupplierId);

    public async Task<PurchaseInquiryDto> GetInquiry(EntityDto input) =>
        await Read.Get(input.Id, (await RequireAccess()).SupplierId);

    public async Task<ProcurementDashboardDto> GetDashboard() => await _reports.Dashboard((await RequireAccess()).SupplierId);

    public async Task<PagedResultDto<QuoteDto>> GetHistory(InquirySearchInput input) =>
        await Read.History(input, (await RequireAccess()).SupplierId);

    public async Task<System.Collections.Generic.List<QuoteDto>> GetVersions(EntityDto input) =>
        await Read.Versions(input.Id, (await RequireAccess()).SupplierId);

    public async Task<List<QuoteDto>> GetQuoteSheet(EntityDto input) =>
        await Read.Versions(input.Id, (await RequireAccess()).SupplierId, sameSheet: true);

    [DisableAuditing]
    public Task<List<QuoteDto>> SubmitSheet(SubmitQuoteSheetInput input) =>
        SaveRevisions(input.Lines, withdraw: false);

    [DisableAuditing]
    public async Task<QuoteDto> Submit(SubmitSupplierQuoteInput input) =>
        (await SaveRevisions([input], withdraw: false)).Single();

    public async Task<QuoteDto> Withdraw(QuoteVersionInput input) =>
        (await SaveRevisions([input], withdraw: true)).Single();

    public async Task Decline(EntityDto input)
    {
        var access = await RequireAccess(true);
        var (line, inquiry, invitation) = await GetInvitation(input.Id, access.SupplierId);
        if (invitation.DeclinedAt.HasValue) return;
        await EnsureOpen(line.Id, inquiry);
        var quote = await Data.ForTenant(Data.Quotes).FirstOrDefaultAsync(row => row.InvitationId == invitation.Id);
        if (quote != null && await Data.ForTenant(Data.Revisions)
                .AnyAsync(row => row.QuoteId == quote.Id && row.Version == quote.CurrentVersion && !row.IsWithdrawn))
            throw new UserFriendlyException("请先撤回报价再选择不参与。");
        await LockInquiry(inquiry);
        EnsureBeforeDeadline(inquiry);
        invitation.DeclinedAt = DateTimeOffset.UtcNow;
        await CurrentUnitOfWork.SaveChangesAsync();
        await _notices.Buyer(inquiry, $"厂商 {invitation.SupplierName} 不参与询价 {inquiry.Number} 的 {line.ProductName}");
    }

    public async Task<AwardDto> ConfirmAward(EntityDto input)
    {
        var access = await RequireAccess(true);
        var awards = Data.ForTenant(Data.Awards);
        var result = await (from quote in Data.QuoteHistory()
                            join award in awards on quote.Revision.Id equals award.QuoteRevisionId
                            where award.Id == input.Id && quote.Invitation.SupplierId == access.SupplierId
                            select new { award, quote.Inquiry }).FirstOrDefaultAsync()
            ?? throw new EntityNotFoundException(typeof(PurchaseAward), input.Id);
        if (!result.award.AcceptedAt.HasValue)
        {
            await LockInquiry(result.Inquiry);
            var accepted = await awards.AsNoTracking().FirstAsync(row => row.Id == input.Id);
            if (accepted.AcceptedAt.HasValue)
                return ProcurementReadModel.ToAward(accepted, access.SupplierId);

            result.award.AcceptedAt = DateTimeOffset.UtcNow;
            result.award.AcceptedByUserId = AbpSession.GetUserId();
            await CurrentUnitOfWork.SaveChangesAsync();
            await _notices.Buyer(result.Inquiry, $"询价 {result.Inquiry.Number} 的中标厂商已确认接单");
        }
        return ProcurementReadModel.ToAward(result.award, access.SupplierId);
    }

    public async Task<AttachmentContentDto> GetAttachment(EntityDto input)
    {
        var supplierId = (await RequireAccess()).SupplierId;
        var inquiryIds = Data.VisibleInquiries(supplierId).Select(row => row.Id);
        var quoteIds = Data.QuoteHistory().Where(row => row.Invitation.SupplierId == supplierId)
            .Select(row => row.Revision.Id);
        return await ReadFile(Files(input.Id).Where(file =>
            (file.InquiryId.HasValue && inquiryIds.Contains(file.InquiryId.Value)) ||
            (file.QuoteRevisionId.HasValue && quoteIds.Contains(file.QuoteRevisionId.Value))), input.Id);
    }

    private async Task<List<QuoteDto>> SaveRevisions(IReadOnlyList<QuoteVersionInput> inputs, bool withdraw)
    {
        var access = await RequireAccess(true);
        if (inputs == null || inputs.Count is < 1 or > 100 || inputs.Any(input => input == null))
            throw new UserFriendlyException("请选择要报价的产品。");
        var ids = inputs.Select(input => input.LineId).Distinct().ToArray();
        if (ids.Length != inputs.Count) throw new UserFriendlyException("同一产品明细不能重复报价。");
        var rows = await (from invite in Data.ForTenant(Data.Invitations)
                          join line in Data.ForTenant(Data.Lines) on invite.LineId equals line.Id
                          join inquiry in Data.ForTenant(Data.Inquiries) on line.InquiryId equals inquiry.Id
                          where ids.Contains(line.Id) && invite.SupplierId == access.SupplierId
                          select new { Line = line, Inquiry = inquiry, Invite = invite }).ToDictionaryAsync(row => row.Line.Id);
        if (rows.Count != inputs.Count) throw new EntityNotFoundException(typeof(PurchaseInquiryLine), ids.First(id => !rows.ContainsKey(id)));
        var sheet = rows[ids[0]].Inquiry;
        if (rows.Values.Any(row => row.Inquiry.Id != sheet.Id))
            throw new UserFriendlyException("一份报价只能包含同一张询价单的明细。");

        await LockInquiry(sheet);
        EnsureBeforeDeadline(sheet);
        if (rows.Values.Any(row => row.Invite.DeclinedAt.HasValue) ||
            await Data.ForTenant(Data.Awards).AnyAsync(award => ids.Contains(award.LineId)))
            throw new UserFriendlyException("所选明细含已放弃或已定标的产品，请刷新后重试。");

        var history = Data.QuoteHistory().Where(row => row.Inquiry.Id == sheet.Id && row.Invitation.SupplierId == access.SupplierId);
        var current = await history.Where(row => ids.Contains(row.Line.Id) && row.Revision.Version == row.Quote.CurrentVersion)
            .ToDictionaryAsync(row => row.Line.Id);
        var user = await GetCurrentUserAsync();
        var now = DateTimeOffset.UtcNow;
        var pending = new List<(ProcurementRepository.QuoteContext Row, List<ProcurementAttachment> Files)>();
        foreach (var input in inputs)
        {
            var row = rows[input.LineId];
            current.TryGetValue(input.LineId, out var prior);
            if (input.ExpectedVersion != (prior?.Revision.Version ?? 0))
                throw new UserFriendlyException($"{row.Line.ProductName} 的报价已有新版本，请刷新后重试。");
            if (withdraw && (prior == null || prior.Revision.IsWithdrawn))
                throw new UserFriendlyException("暂无可撤回的报价。");
            var details = input as SubmitSupplierQuoteInput;
            if (details != null)
            {
                if (!Validator.TryValidateObject(details, new ValidationContext(details), null, true))
                    throw new UserFriendlyException($"请核对 {row.Line.ProductName} 的报价条件。");
                if (details.ValidUntil <= now || details.DeliveryDate.Date < now.UtcDateTime.Date)
                    throw new UserFriendlyException($"请核对 {row.Line.ProductName} 的交货日期和报价有效期。");
                if (details.NetPrice != decimal.Round(details.NetPrice, 6) ||
                    details.TaxRate != decimal.Round(details.TaxRate, 4) || details.Freight != decimal.Round(details.Freight, 2))
                    throw new UserFriendlyException("单价、税率和运费的小数位分别不能超过 6、4 和 2 位。");
            }
            var revision = new SupplierQuoteRevision
            {
                TenantId = AbpSession.TenantId, IsWithdrawn = withdraw, SubmittedAt = now,
                SubmittedByUserId = user.Id, SubmittedByName = user.GetDisplayName(),
                Unit = details?.Unit, NetPrice = details?.NetPrice ?? 0, TaxRate = details?.TaxRate ?? 0,
                Freight = details?.Freight ?? 0, Scope = details?.Scope, DeliveryDate = details?.DeliveryDate.Date,
                ValidUntil = details?.ValidUntil, Notes = details?.Notes?.Trim()
            };
            if (!withdraw && !ProcurementReadModel.DeliveredTotal(row.Line, revision).HasValue)
                throw new UserFriendlyException($"{row.Line.ProductName} 缺少单件重量，请按询价单位报价。");
            pending.Add((new ProcurementRepository.QuoteContext
            {
                Inquiry = sheet, Line = row.Line, Invitation = row.Invite, Quote = prior?.Quote ??
                    new SupplierQuote { TenantId = AbpSession.TenantId, InvitationId = row.Invite.Id },
                Revision = revision
            }, ParseAttachments(details?.Attachments)));
        }

        // Reuse the earliest selected line's document when merging previously separate quotes.
        var existing = current.Values.OrderBy(row => row.Line.Id).FirstOrDefault();
        var number = existing == null ? await Data.NextNumber("QUO", now) : existing.Revision.QuoteNumber ?? existing.Quote.Number;
        var lastVersion = existing == null ? 0 : await history
            .Where(row => (row.Revision.QuoteNumber ?? row.Quote.Number) == number)
            .MaxAsync(row => (int?)row.Revision.Version) ?? 0;
        var version = checked(Math.Max(lastVersion, inputs.Max(input => input.ExpectedVersion)) + 1);
        foreach (var (row, files) in pending)
        {
            row.Quote.CurrentVersion = version;
            if (row.Quote.IsTransient())
            {
                row.Quote.Number = number;
                await Data.Quotes.InsertAndGetIdAsync(row.Quote);
            }
            row.Revision.QuoteId = row.Quote.Id;
            row.Revision.QuoteNumber = number;
            row.Revision.Version = version;
            var revisionId = await Data.Revisions.InsertAndGetIdAsync(row.Revision);
            foreach (var file in files)
            {
                file.TenantId = AbpSession.TenantId;
                file.QuoteRevisionId = revisionId;
                await Data.Attachments.InsertAsync(file);
            }
        }
        await CurrentUnitOfWork.SaveChangesAsync();
        await _notices.Buyer(sheet, $"厂商 {access.SupplierName} 已{(withdraw ? "撤回" : "提交")}报价 {number} · V{version}（{pending.Count} 项产品）");
        return pending.Select(item =>
        {
            var dto = ProcurementReadModel.ToQuote(item.Row);
            dto.Attachments = item.Files.Select(file => new AttachmentDto { Id = file.Id, FileName = file.FileName }).ToList();
            return dto;
        }).ToList();
    }

    private async Task<(PurchaseInquiryLine Line, PurchaseInquiry Inquiry, PurchaseInquiryInvitation Invitation)> GetInvitation(
        int lineId, int supplierId)
    {
        var query = from line in Data.ForTenant(Data.Lines)
                    join invite in Data.ForTenant(Data.Invitations) on line.Id equals invite.LineId
                    join inquiry in Data.ForTenant(Data.Inquiries) on line.InquiryId equals inquiry.Id
                    where line.Id == lineId && invite.SupplierId == supplierId
                    select new { line, inquiry, invite };
        var row = await query.FirstOrDefaultAsync() ?? throw new EntityNotFoundException(typeof(PurchaseInquiryLine), lineId);
        return (row.line, row.inquiry, row.invite);
    }

    private async Task EnsureOpen(int lineId, PurchaseInquiry inquiry)
    {
        EnsureBeforeDeadline(inquiry);
        if (await Data.ForTenant(Data.Awards).AnyAsync(row => row.LineId == lineId))
            throw new UserFriendlyException("该明细已定标，报价已关闭。");
    }

    private static void EnsureBeforeDeadline(PurchaseInquiry inquiry)
    {
        if (inquiry.VoidedAt.HasValue) throw new UserFriendlyException("询价已作废。");
        if (!inquiry.IsOpen(DateTimeOffset.UtcNow)) throw new UserFriendlyException("报价已截止。");
    }

    private async Task<SupplierAccessDto> RequireAccess(bool write = false)
    {
        var access = await _members.GetMyAccess();
        if (access == null || (write && !access.CanQuote))
            throw new AbpAuthorizationException("当前账号没有执行此操作的厂商权限。");
        return access;
    }
}
