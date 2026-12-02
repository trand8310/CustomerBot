using System;
using System.Linq;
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

    [DisableAuditing]
    public Task<QuoteDto> Submit(SubmitSupplierQuoteInput input) => SaveRevision(input, input);

    public Task<QuoteDto> Withdraw(QuoteVersionInput input) => SaveRevision(input, null);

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

    private async Task<QuoteDto> SaveRevision(QuoteVersionInput input, SubmitSupplierQuoteInput details)
    {
        var access = await RequireAccess(true);
        var (line, inquiry, invitation) = await GetInvitation(input.LineId, access.SupplierId);
        if (invitation.DeclinedAt.HasValue) throw new UserFriendlyException("该明细已选择不参与。");
        await EnsureOpen(line.Id, inquiry);
        var quote = await Data.ForTenant(Data.Quotes).FirstOrDefaultAsync(row => row.InvitationId == invitation.Id);
        var currentVersion = quote?.CurrentVersion ?? 0;
        if (input.ExpectedVersion != currentVersion)
            throw new UserFriendlyException("本厂报价已有新版本，请刷新后重试。");
        if (details == null && (quote == null || !await Data.ForTenant(Data.Revisions)
            .AnyAsync(row => row.QuoteId == quote.Id && row.Version == currentVersion && !row.IsWithdrawn)))
            throw new UserFriendlyException("暂无可撤回的报价。");

        var attachments = ParseAttachments(details?.Attachments);
        var now = DateTimeOffset.UtcNow;
        if (details != null)
        {
            if (details.ValidUntil <= now || details.DeliveryDate.Date < now.UtcDateTime.Date)
                throw new UserFriendlyException("请核对交货日期和报价有效期。");
            if (details.NetPrice != decimal.Round(details.NetPrice, 6) ||
                details.TaxRate != decimal.Round(details.TaxRate, 4) ||
                details.Freight != decimal.Round(details.Freight, 2))
                throw new UserFriendlyException("单价、税率和运费的小数位分别不能超过 6、4 和 2 位。");
        }

        var user = await GetCurrentUserAsync();
        var revision = new SupplierQuoteRevision
        {
            TenantId = AbpSession.TenantId, Version = checked(currentVersion + 1), IsWithdrawn = details == null,
            SubmittedByUserId = user.Id, SubmittedByName = user.GetDisplayName(), SubmittedAt = now,
            Unit = details?.Unit, NetPrice = details?.NetPrice ?? 0, TaxRate = details?.TaxRate ?? 0,
            Freight = details?.Freight ?? 0, Scope = details?.Scope, DeliveryDate = details?.DeliveryDate.Date,
            ValidUntil = details?.ValidUntil, Notes = details?.Notes?.Trim()
        };
        if (details != null && !ProcurementReadModel.DeliveredTotal(line, revision).HasValue)
            throw new UserFriendlyException("缺少单件重量，请按询价单位报价。");

        await LockInquiry(inquiry);
        EnsureBeforeDeadline(inquiry);
        if (quote == null)
        {
            quote = new SupplierQuote { TenantId = AbpSession.TenantId, InvitationId = invitation.Id, CurrentVersion = revision.Version };
            await Data.Quotes.InsertAndGetIdAsync(quote);
        }
        else quote.CurrentVersion = revision.Version;
        revision.QuoteId = quote.Id;
        var revisionId = await Data.Revisions.InsertAndGetIdAsync(revision);
        foreach (var file in attachments)
        {
            file.TenantId = AbpSession.TenantId;
            file.QuoteRevisionId = revisionId;
            await Data.Attachments.InsertAsync(file);
        }
        await CurrentUnitOfWork.SaveChangesAsync();
        await _notices.Buyer(inquiry, $"厂商 {invitation.SupplierName} 已{(details == null ? "撤回" : "提交")}询价 {inquiry.Number} 的 {line.ProductName} 报价 v{revision.Version}");

        var dto = ProcurementReadModel.ToQuote(new ProcurementRepository.QuoteContext
        {
            Inquiry = inquiry, Line = line, Invitation = invitation, Quote = quote, Revision = revision
        });
        dto.Attachments = attachments.Select(row => new AttachmentDto { Id = row.Id, FileName = row.FileName }).ToList();
        return dto;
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
