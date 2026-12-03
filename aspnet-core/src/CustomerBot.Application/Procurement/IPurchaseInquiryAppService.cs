using System.Collections.Generic;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using CustomerBot.Procurement.Dto;

namespace CustomerBot.Procurement;

public interface IPurchaseInquiryAppService : IApplicationService
{
    Task<System.Collections.Generic.List<QuoteDto>> GetQuoteSheet(EntityDto input);
    Task<PagedResultDto<PurchaseInquiryDto>> GetAll(InquirySearchInput input);
    Task<PurchaseInquiryDto> Get(EntityDto input);
    Task<List<InquiryChangeDto>> GetChanges(EntityDto input);
    Task<PurchaseInquiryDto> Create(CreatePurchaseInquiryInput input);
    Task<PagedResultDto<QuoteDto>> GetQuotes(QuoteSearchInput input);
    Task<List<QuoteDto>> GetQuoteVersions(EntityDto input);
    Task<PagedResultDto<AwardArchiveDto>> GetAwards(QuoteSearchInput input);
    Task<ProcurementDashboardDto> GetDashboard();
    Task<PurchaseInquiryDto> Update(UpdatePurchaseInquiryInput input);
    Task Delete(EntityDto input);
    Task<PurchaseInquiryDto> Close(EntityDto input);
    Task<PurchaseInquiryDto> Void(VoidPurchaseInquiryInput input);
    Task<List<QuoteDto>> GetComparison(EntityDto input);
    Task<AwardDto> Award(AwardQuoteInput input);
    Task<AttachmentContentDto> GetAttachment(EntityDto input);
}
