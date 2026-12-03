using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using CustomerBot.Procurement.Dto;

namespace CustomerBot.Procurement;

public interface ISupplierQuoteAppService : IApplicationService
{
    Task<System.Collections.Generic.List<QuoteDto>> GetQuoteSheet(EntityDto input);
    Task<PagedResultDto<PurchaseInquiryDto>> GetInvitations(InquirySearchInput input);
    Task<PurchaseInquiryDto> GetInquiry(EntityDto input);
    Task<ProcurementDashboardDto> GetDashboard();
    Task<PagedResultDto<QuoteDto>> GetHistory(InquirySearchInput input);
    Task<System.Collections.Generic.List<QuoteDto>> GetVersions(EntityDto input);
    Task<System.Collections.Generic.List<QuoteDto>> SubmitSheet(SubmitQuoteSheetInput input);
    Task<QuoteDto> Submit(SubmitSupplierQuoteInput input);
    Task<QuoteDto> Withdraw(QuoteVersionInput input);
    Task Decline(EntityDto input);
    Task<AwardDto> ConfirmAward(EntityDto input);
    Task<AttachmentContentDto> GetAttachment(EntityDto input);
}
