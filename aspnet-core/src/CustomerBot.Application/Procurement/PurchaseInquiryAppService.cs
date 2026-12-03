using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Authorization;
using CustomerBot.Procurement.Dto;
using CustomerBot.Products;
using CustomerBot.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Procurement;

[AbpAuthorize(AppPermissions.Pages_Administration_PurchaseInquiries)]
public class PurchaseInquiryAppService : ProcurementServiceBase, IPurchaseInquiryAppService
{
    private readonly ProcurementReports _reports;
    private readonly IRepository<Product> _products;
    private readonly IRepository<Supplier> _suppliers;
    private readonly ProcurementNoticeService _notices;

    public PurchaseInquiryAppService(ProcurementRepository data, ProcurementReadModel read,
        ProcurementReports reports, IRepository<Product> products, IRepository<Supplier> suppliers,
        ProcurementNoticeService notices) : base(data, read)
    {
        _reports = reports;
        _products = products;
        _suppliers = suppliers;
        _notices = notices;
    }

    public Task<PagedResultDto<PurchaseInquiryDto>> GetAll(InquirySearchInput input) => Read.List(input);
    public Task<PurchaseInquiryDto> Get(EntityDto input) => Read.Get(input.Id);

    public async Task<List<InquiryChangeDto>> GetChanges(EntityDto input)
    {
        await FindInquiry(input.Id);
        return await Data.ForTenant(Data.Changes).Where(row => row.InquiryId == input.Id)
            .OrderByDescending(row => row.Id).Select(row => new InquiryChangeDto
            {
                Id = row.Id, Action = row.Action, ActorName = row.ActorName,
                At = row.CreationTime, SnapshotJson = row.SnapshotJson
            }).ToListAsync();
    }

    public Task<PagedResultDto<QuoteDto>> GetQuotes(QuoteSearchInput input) => Read.History(input);
    public Task<List<QuoteDto>> GetQuoteSheet(EntityDto input) => Read.Versions(input.Id, sameSheet: true);
    public Task<List<QuoteDto>> GetQuoteVersions(EntityDto input) => Read.Versions(input.Id);
    public Task<PagedResultDto<AwardArchiveDto>> GetAwards(QuoteSearchInput input) => _reports.Awards(input);
    public Task<ProcurementDashboardDto> GetDashboard() => _reports.Dashboard();

    [DisableAuditing]
    public Task<PurchaseInquiryDto> Create(CreatePurchaseInquiryInput input) => Save(input, null);

    [DisableAuditing]
    public async Task<PurchaseInquiryDto> Update(UpdatePurchaseInquiryInput input)
    {
        var inquiry = await FindInquiry(input.Id);
        if (!inquiry.IsOpen(DateTimeOffset.UtcNow) || await Data.HasResponses(inquiry.Id))
            throw new UserFriendlyException("只能修改尚未截止且厂商未响应的询价。");
        if (inquiry.WriteStamp != input.Version)
            throw new UserFriendlyException("询价已更新，请刷新后再修改。");

        var oldSuppliers = await SupplierIds(inquiry.Id);
        var updated = await Save(input, inquiry);
        var removed = oldSuppliers.Except(await SupplierIds(inquiry.Id)).ToArray();
        await _notices.Suppliers(removed, $"询价 {inquiry.Number} 已取消对贵厂的邀请", inquiry.Id, listOnly: true);
        return updated;
    }

    public async Task Delete(EntityDto input)
    {
        var inquiry = await FindInquiry(input.Id);
        if (inquiry.VoidedAt.HasValue || await Data.HasResponses(inquiry.Id))
            throw new UserFriendlyException("只能删除未作废且厂商未响应的询价。");
        await LockInquiry(inquiry);
        await RecordChange(inquiry, "删除");
        await _notices.Suppliers(await SupplierIds(inquiry.Id), $"询价 {inquiry.Number} 已删除", inquiry.Id, listOnly: true);
        await Data.Inquiries.DeleteAsync(inquiry);
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    public async Task<PurchaseInquiryDto> Close(EntityDto input)
    {
        var inquiry = await FindInquiry(input.Id);
        if (!inquiry.IsOpen(DateTimeOffset.UtcNow))
            throw new UserFriendlyException("当前询价已截止或作废。");
        await LockInquiry(inquiry);
        var now = DateTimeOffset.UtcNow;
        if (now >= inquiry.ClosesAt) throw new UserFriendlyException("报价已截止。");
        inquiry.ClosedAt = now;
        inquiry.ClosedByUserId = AbpSession.GetUserId();
        await CurrentUnitOfWork.SaveChangesAsync();
        await RecordChange(inquiry, "提前截止");
        await _notices.Suppliers(await SupplierIds(inquiry.Id), $"询价 {inquiry.Number} 已提前截止", inquiry.Id);
        return await Read.Get(inquiry.Id);
    }

    public async Task<PurchaseInquiryDto> Void(VoidPurchaseInquiryInput input)
    {
        var inquiry = await FindInquiry(input.Id);
        var lineIds = Data.ForTenant(Data.Lines).Where(row => row.InquiryId == inquiry.Id).Select(row => row.Id);
        if (inquiry.VoidedAt.HasValue || await Data.ForTenant(Data.Awards).AnyAsync(row => lineIds.Contains(row.LineId)))
            throw new UserFriendlyException("已作废或已定标的询价不能作废。");
        await LockInquiry(inquiry);
        inquiry.VoidedAt = DateTimeOffset.UtcNow;
        inquiry.VoidedByUserId = AbpSession.GetUserId();
        inquiry.VoidReason = input.Reason.Trim();
        await CurrentUnitOfWork.SaveChangesAsync();
        await RecordChange(inquiry, "作废");
        await _notices.Suppliers(await SupplierIds(inquiry.Id), $"询价 {inquiry.Number} 已作废", inquiry.Id);
        return await Read.Get(inquiry.Id);
    }

    private async Task<PurchaseInquiry> FindInquiry(int id) =>
        await Data.ForTenant(Data.Inquiries).FirstOrDefaultAsync(row => row.Id == id)
            ?? throw new EntityNotFoundException(typeof(PurchaseInquiry), id);

    private async Task<PurchaseInquiryDto> Save(CreatePurchaseInquiryInput input, PurchaseInquiry inquiry)
    {
        if (input.ClosesAt <= DateTimeOffset.UtcNow) throw new UserFriendlyException("报价截止时间必须晚于当前时间。");
        if (input.Lines == null || input.Lines.Count == 0 || input.Lines.Any(line => line == null))
            throw new UserFriendlyException("请选择至少一个产品明细。");

        var requested = input.Lines.Select(line => new
        {
            Line = line,
            SupplierIds = (line.SupplierIds ?? input.SupplierIds ?? []).Distinct().ToArray()
        }).ToList();
        if (requested.Any(row => row.SupplierIds.Length == 0))
            throw new UserFriendlyException("每条明细至少需要指定一家厂商。");

        var productIds = requested.Select(row => row.Line.ProductId).Distinct().ToArray();
        var supplierIds = requested.SelectMany(row => row.SupplierIds).Distinct().ToArray();
        var products = await Data.ForTenant(_products).Where(row => productIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id);
        var suppliers = await Data.ForTenant(_suppliers).Where(row => supplierIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id);
        if (products.Count != productIds.Length || suppliers.Count != supplierIds.Length)
            throw new UserFriendlyException("产品或厂商不存在，请刷新档案后重试。");
        if (requested.Any(row => row.Line.Quantity != decimal.Round(row.Line.Quantity, 6)))
            throw new UserFriendlyException("需求数量最多保留 6 位小数。");

        var attachments = ParseAttachments(input.Attachments);
        var tenantId = AbpSession.TenantId;
        var isNew = inquiry == null;
        inquiry ??= new PurchaseInquiry { TenantId = tenantId, Number = await Data.NextNumber("RFQ", DateTimeOffset.UtcNow) };
        if (!isNew)
        {
            await LockInquiry(inquiry);
            if (!inquiry.IsOpen(DateTimeOffset.UtcNow))
                throw new UserFriendlyException("报价已截止。");
            await ReplaceDetails(inquiry.Id, ((UpdatePurchaseInquiryInput)input).RetainAttachmentIds, attachments.Count);
        }
        inquiry.Title = input.Title.Trim();
        inquiry.ClosesAt = input.ClosesAt;
        inquiry.SealedBids = input.SealedBids;
        inquiry.RequiresInvoice = input.RequiresInvoice;
        inquiry.DeliveryAddress = input.DeliveryAddress?.Trim();
        inquiry.Notes = input.Notes?.Trim();
        var inquiryId = isNew ? await Data.Inquiries.InsertAndGetIdAsync(inquiry) : inquiry.Id;

        // Allocate all line IDs together so publication remains atomic without one flush per line.
        var lines = requested.Select(row =>
        {
            var product = products[row.Line.ProductId];
            return new PurchaseInquiryLine
            {
                TenantId = tenantId, InquiryId = inquiryId, ProductId = product.Id, ProductName = product.Name,
                Unit = product.Unit, Material = product.Material, Specification = product.Specification,
                Drawing = product.Drawing, KgPerPiece = product.KgPerPiece, Quantity = row.Line.Quantity,
                RequiredDeliveryDate = row.Line.RequiredDeliveryDate?.Date
            };
        }).ToList();
        foreach (var line in lines) await Data.Lines.InsertAsync(line);
        await CurrentUnitOfWork.SaveChangesAsync();

        for (var index = 0; index < lines.Count; index++)
        {
            foreach (var supplierId in requested[index].SupplierIds)
                await Data.Invitations.InsertAsync(new PurchaseInquiryInvitation
                {
                    TenantId = tenantId, LineId = lines[index].Id, SupplierId = supplierId,
                    SupplierName = suppliers[supplierId].Name
                });
        }
        foreach (var file in attachments)
        {
            file.TenantId = tenantId;
            file.InquiryId = inquiryId;
            await Data.Attachments.InsertAsync(file);
        }
        await CurrentUnitOfWork.SaveChangesAsync();
        await RecordChange(inquiry, isNew ? "发起" : "修改");
        await _notices.Suppliers(supplierIds,
            $"询价 {inquiry.Number} {(isNew ? "邀请您报价" : "已修改，请查看最新要求")}", inquiryId);
        return await Read.Get(inquiryId);
    }

    private async Task<int[]> SupplierIds(int inquiryId) => await Data.InquiryInvitations(inquiryId)
        .Select(row => row.SupplierId).Distinct().ToArrayAsync();

    private async Task RecordChange(PurchaseInquiry inquiry, string action)
    {
        var detail = await Read.Get(inquiry.Id);
        var actor = await GetCurrentUserAsync();
        var snapshot = new
        {
            detail.Title, detail.ClosesAt, detail.ClosedAt, detail.VoidedAt, detail.VoidReason,
            detail.SealedBids, detail.RequiresInvoice, detail.DeliveryAddress, detail.Notes,
            Lines = detail.Lines.Select(line => new
            {
                line.ProductName, line.Material, line.Specification, line.Drawing, line.Unit,
                line.Quantity, line.RequiredDeliveryDate,
                Suppliers = line.Invitations.Select(invite => invite.SupplierName).ToArray()
            }).ToArray(),
            Attachments = detail.Attachments.Select(file => file.FileName).ToArray()
        };
        await Data.Changes.InsertAsync(new PurchaseInquiryChange
        {
            TenantId = AbpSession.TenantId, InquiryId = inquiry.Id, Action = action,
            ActorName = actor.GetDisplayName(), SnapshotJson = JsonSerializer.Serialize(snapshot)
        });
    }

    private async Task ReplaceDetails(int inquiryId, int[] retainIds, int newAttachmentCount)
    {
        var files = await Data.ForTenant(Data.Attachments).Where(row => row.InquiryId == inquiryId).ToListAsync();
        var keep = retainIds?.Distinct().ToArray() ?? files.Select(row => row.Id).ToArray();
        if (keep.Any(id => !files.Any(file => file.Id == id)))
            throw new UserFriendlyException("部分询价附件已变化，请刷新后重试。");
        if (keep.Length + newAttachmentCount > 3)
            throw new UserFriendlyException("询价最多保留 3 个附件。");

        foreach (var invite in await Data.InquiryInvitations(inquiryId).ToListAsync())
            await Data.Invitations.DeleteAsync(invite);
        foreach (var file in files.Where(row => !keep.Contains(row.Id)))
            await Data.Attachments.DeleteAsync(file);
        await CurrentUnitOfWork.SaveChangesAsync();

        foreach (var line in await Data.ForTenant(Data.Lines).Where(row => row.InquiryId == inquiryId).ToListAsync())
            await Data.Lines.DeleteAsync(line);
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    public async Task<List<QuoteDto>> GetComparison(EntityDto input)
    {
        var line = await Data.ForTenant(Data.Lines).FirstOrDefaultAsync(row => row.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(PurchaseInquiryLine), input.Id);
        var inquiry = await Read.Get(line.InquiryId);
        if (inquiry.SealedBids && inquiry.ClosedAt == null && inquiry.ClosesAt > DateTimeOffset.UtcNow)
            throw new UserFriendlyException("暗标询价截止后才能比价。");

        var now = DateTimeOffset.UtcNow;
        var quotes = inquiry.Lines.Single(row => row.Id == line.Id).Invitations
            .Select(invite => invite.Quote)
            .Where(quote => quote != null && !quote.IsWithdrawn && quote.ValidUntil > now && quote.DeliveredTotal.HasValue)
            .OrderBy(quote => quote.DeliveredTotal).ThenBy(quote => quote.SupplierId).ToList();
        if (quotes.Count > 0)
            foreach (var quote in quotes)
                quote.IsLowest = quote.DeliveredTotal == quotes[0].DeliveredTotal;
        return quotes;
    }

    public async Task<AwardDto> Award(AwardQuoteInput input)
    {
        var quote = await Data.QuoteHistory().FirstOrDefaultAsync(row => row.Revision.Id == input.QuoteRevisionId)
            ?? throw new EntityNotFoundException(typeof(SupplierQuoteRevision), input.QuoteRevisionId);
        var now = DateTimeOffset.UtcNow;
        if (quote.Inquiry.VoidedAt.HasValue)
            throw new UserFriendlyException("询价已作废，不能定标。");
        if (!quote.Inquiry.CanRevealQuotes(now))
            throw new UserFriendlyException("暗标询价截止后才能定标。");
        if (quote.Quote.CurrentVersion != quote.Revision.Version || quote.Revision.IsWithdrawn ||
            quote.Revision.ValidUntil <= now || quote.Invitation.DeclinedAt.HasValue)
            throw new UserFriendlyException("请选择最新且仍有效的报价。");
        if (!ProcurementReadModel.DeliveredTotal(quote.Line, quote.Revision).HasValue)
            throw new UserFriendlyException("无法换算报价单位，请核对单件重量。");
        if (await Data.ForTenant(Data.Awards).AnyAsync(row => row.LineId == quote.Line.Id))
            throw new UserFriendlyException("该明细已经定标。");

        await LockInquiry(quote.Inquiry);
        var award = new PurchaseAward
        {
            TenantId = AbpSession.TenantId, LineId = quote.Line.Id, QuoteRevisionId = quote.Revision.Id,
            AwardedByUserId = AbpSession.GetUserId(), AwardedAt = now, Reason = input.Reason.Trim()
        };
        await Data.Awards.InsertAndGetIdAsync(award);
        await _notices.Suppliers([quote.Invitation.SupplierId],
            $"询价 {quote.Inquiry.Number} 的 {quote.Line.ProductName} 已定标，请确认接单", quote.Inquiry.Id);
        return ProcurementReadModel.ToAward(award, quote.Invitation.SupplierId);
    }

    public Task<AttachmentContentDto> GetAttachment(EntityDto input)
    {
        var now = DateTimeOffset.UtcNow;
        var visibleQuotes = Data.VisibleQuoteHistory(null, now);
        var inquiries = Data.ForTenant(Data.Inquiries);
        return ReadFile(Files(input.Id).Where(file => inquiries.Any(row => row.Id == file.InquiryId) ||
            visibleQuotes.Any(row => row.Revision.Id == file.QuoteRevisionId)), input.Id);
    }
}
