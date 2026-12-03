using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.UI;
using Abp.Runtime.Session;
using CustomerBot.Authorization.Roles;
using CustomerBot.Procurement;
using CustomerBot.Procurement.Dto;
using CustomerBot.Products;
using CustomerBot.Products.Dto;
using CustomerBot.Suppliers;
using CustomerBot.Suppliers.Dto;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Procurement;

public class ProcurementWorkflowTests : CustomerBotTestBase
{
    [Fact]
    public async Task Assigned_suppliers_share_versioned_quotes_and_only_the_winner_can_accept()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var role = new Role(AbpSession.TenantId, "Supplier", "Supplier");
            (await Resolve<RoleManager>().CreateAsync(role)).Succeeded.ShouldBeTrue();
        });
        var suppliers = Resolve<ISupplierAppService>();
        var activation = Resolve<ISupplierAccountActivationAppService>();
        async Task<SupplierDto> Supplier(string login)
        {
            var supplier = await suppliers.CreateAsync(new CreateSupplierDto
            {
                Name = login, Phone = "10000", Contact = "Sales", Capabilities = "Cutting",
                Account = new SupplierAccountInput { UserName = login, EmailAddress = login + "@example.com" }
            });
            await activation.Activate(new ActivateSupplierAccountInput
            {
                TenantId = supplier.ActivationTenantId, Token = supplier.ActivationToken, Password = "Supplier123!"
            });
            return supplier;
        }
        var first = await Supplier("FactoryA");
        var second = await Supplier("FactoryB");
        var product = await Resolve<IProductAppService>().CreateAsync(new CreateProductDto
        {
            Name = "Base plate", Material = "Q355B", Specification = "100x100", Unit = "件", KgPerPiece = 2m
        });
        var buyers = Resolve<IPurchaseInquiryAppService>();
        var quotes = Resolve<ISupplierQuoteAppService>();
        var inquiry = await buyers.Create(new CreatePurchaseInquiryInput
        {
            Title = "Base plate request", ClosesAt = DateTimeOffset.UtcNow.AddDays(1), SupplierIds = [first.Id],
            Lines = [new CreateInquiryLineInput { ProductId = product.Id, Quantity = 10 },
                     new CreateInquiryLineInput { ProductId = product.Id, Quantity = 20, SupplierIds = [second.Id] }],
            Attachments = [new ProcurementAttachmentInput { FileName = "drawing.txt", ContentBase64 = "YQ==" }]
        });
        inquiry.Number.ShouldMatch(@"^RFQ-\d{8}-0001$");
        var revised = await buyers.Update(new UpdatePurchaseInquiryInput
        {
            Id = inquiry.Id, Version = inquiry.Version.Value, Title = "Revised request",
            ClosesAt = inquiry.ClosesAt, SupplierIds = [first.Id],
            Lines = [new CreateInquiryLineInput { ProductId = product.Id, Quantity = 10 },
                     new CreateInquiryLineInput { ProductId = product.Id, Quantity = 20, SupplierIds = [second.Id] }],
            RetainAttachmentIds = [inquiry.Attachments.Single().Id]
        });
        revised.Number.ShouldBe(inquiry.Number);
        revised.Title.ShouldBe("Revised request");
        revised.Attachments.Single().Id.ShouldBe(inquiry.Attachments.Single().Id);
        revised.Number.ShouldBe(inquiry.Number);
        revised.Revision.ShouldBe(2);
        revised.Version.ShouldNotBe(inquiry.Version);
        var changes = await buyers.GetChanges(new EntityDto(inquiry.Id));
        changes.Select(change => change.Action).ShouldBe(new[] { "修改", "发起" });
        changes[0].SnapshotJson.ShouldContain("Revised request");
        changes[1].SnapshotJson.ShouldContain("Base plate request");
        inquiry = revised;

        var removable = await buyers.Create(new CreatePurchaseInquiryInput
        {
            Title = "Remove test", ClosesAt = DateTimeOffset.UtcNow.AddDays(1), SupplierIds = [first.Id],
            Lines = [new CreateInquiryLineInput { ProductId = product.Id, Quantity = 10 }]
        });
        await buyers.Delete(new EntityDto(removable.Id));
        await Should.ThrowAsync<EntityNotFoundException>(() => buyers.Get(new EntityDto(removable.Id)));

        var line = inquiry.Lines[0];
        var submit = new SubmitSupplierQuoteInput
        {
            LineId = line.Id, Unit = "kg", NetPrice = 2m, TaxRate = 10m, Freight = 5m,
            Scope = "包工包料", DeliveryDate = DateTime.UtcNow.AddDays(5).Date,
            ValidUntil = DateTimeOffset.UtcNow.AddDays(7)
        };

        LoginAsTenant("Default", "FactoryB");
        (await quotes.GetInquiry(new EntityDto(inquiry.Id))).Lines.ShouldHaveSingleItem().Id.ShouldBe(inquiry.Lines[1].Id);
        await Should.ThrowAsync<EntityNotFoundException>(() => quotes.Submit(submit));

        LoginAsTenant("Default", "FactoryA");
        var inbox = Resolve<ProcurementInboxAppService>();
        var invitations = await inbox.GetRecent();
        invitations.Items.Any(item => item.Message.Contains(inquiry.Number)).ShouldBeTrue();
        var invitationNotice = invitations.Items.First(item => item.Message.Contains(inquiry.Number));
        invitationNotice.Path.ShouldBe($"/app/supplier-inquiries?id={inquiry.Id}");
        await inbox.MarkRead(invitationNotice.Id);
        (await inbox.GetRecent()).Items.Single(item => item.Id == invitationNotice.Id).State.ShouldBe("Read");
        LoginAsDefaultTenantAdmin();
        var reminder = Resolve<InquiryDeadlineReminderWorker>();
        await reminder.RunOnce();
        LoginAsTenant("Default", "FactoryA");
        (await inbox.GetRecent()).Items.Any(item => item.Message.Contains("24 小时内截止")).ShouldBeTrue();
        var reminderCount = (await inbox.GetRecent()).Items.Count(item => item.Message.Contains("24 小时内截止"));
        LoginAsDefaultTenantAdmin();
        await reminder.RunOnce();
        LoginAsTenant("Default", "FactoryA");
        (await inbox.GetRecent()).Items.Count(item => item.Message.Contains("24 小时内截止")).ShouldBe(reminderCount);
        (await quotes.GetAttachment(new EntityDto(inquiry.Attachments.Single().Id))).ContentBase64.ShouldBe("YQ==");
        var memberService = Resolve<ISupplierMemberAppService>();
        var editor = await memberService.Create(new CreateSupplierMemberInput
        {
            Name = "Editor", UserName = "editor", EmailAddress = "editor@example.com",
            CanQuote = true, InitialPassword = "Supplier123!"
        });
        var reader = await memberService.Create(new CreateSupplierMemberInput
        {
            Name = "Viewer", UserName = "viewer", EmailAddress = "viewer@example.com",
            CanQuote = false, InitialPassword = "Supplier123!"
        });
        var firstVersion = await quotes.Submit(submit);
        var listed = (await quotes.GetInvitations(new InquirySearchInput())).Items.Single(item => item.Id == inquiry.Id);
        listed.QuotedLineCount.ShouldBe(1);
        listed.InvitedLineCount.ShouldBe((await quotes.GetInquiry(new EntityDto(inquiry.Id))).Lines.Count);
        firstVersion.QuoteNumber.ShouldMatch(@"^QUO-\d{8}-0001$");
        firstVersion.Version.ShouldBe(1);
        (await quotes.GetVersions(new EntityDto(firstVersion.Id))).ShouldHaveSingleItem();
        firstVersion.DeliveredTotal.ShouldBe(49m);
        var supplierDashboard = await quotes.GetDashboard();
        supplierDashboard.Quoted.ShouldBe(1);
        supplierDashboard.Pending.ShouldBeEmpty();
        supplierDashboard.Trend.Sum(day => day.Offers).ShouldBe(1);

        LoginAsTenant("Default", reader.UserName);
        (await quotes.GetHistory(new InquirySearchInput())).TotalCount.ShouldBe(1);
        await Should.ThrowAsync<AbpAuthorizationException>(() => quotes.Submit(submit));
        await Should.ThrowAsync<AbpAuthorizationException>(() => buyers.Get(new EntityDto(inquiry.Id)));

        LoginAsTenant("Default", editor.UserName);
        await Should.ThrowAsync<UserFriendlyException>(() => quotes.Submit(submit));
        submit.ExpectedVersion = 1;
        submit.Attachments = [new ProcurementAttachmentInput { FileName = "quote.txt", ContentBase64 = "Yg==" }];
        var secondVersion = await quotes.Submit(submit);
        secondVersion.QuoteNumber.ShouldBe(firstVersion.QuoteNumber);
        secondVersion.SubmittedByUserId.ShouldBe(AbpSession.GetUserId());
        (await quotes.GetHistory(new InquirySearchInput())).TotalCount.ShouldBe(2);
        (await quotes.GetVersions(new EntityDto(secondVersion.Id))).Select(row => row.Version)
            .ShouldBe(new[] { 2, 1 });

        LoginAsDefaultTenantAdmin();
        var buyerView = await buyers.Get(new EntityDto(inquiry.Id));
        buyerView.Lines[0].Invitations.Single().Quote.Attachments.ShouldHaveSingleItem().FileName.ShouldBe("quote.txt");
        await Should.ThrowAsync<UserFriendlyException>(() =>
            buyers.Award(new AwardQuoteInput { QuoteRevisionId = firstVersion.Id, Reason = "Price" }));
        var comparison = (await buyers.GetComparison(new EntityDto(line.Id))).ShouldHaveSingleItem();
        comparison.Id.ShouldBe(secondVersion.Id);
        comparison.IsLowest.ShouldBeTrue();
        await Should.ThrowAsync<UserFriendlyException>(() => buyers.Delete(new EntityDto(inquiry.Id)));
        var closed = await buyers.Close(new EntityDto(inquiry.Id));
        closed.ClosedAt.ShouldNotBeNull();
        closed.ClosesAt.ShouldBe(inquiry.ClosesAt);
        var award = await buyers.Award(new AwardQuoteInput { QuoteRevisionId = secondVersion.Id, Reason = "Price" });
        (await buyers.GetQuotes(new QuoteSearchInput { LineId = line.Id })).TotalCount.ShouldBe(2);
        (await buyers.GetQuoteVersions(new EntityDto(secondVersion.Id))).Count.ShouldBe(2);
        (await buyers.GetChanges(new EntityDto(inquiry.Id))).First().Action.ShouldBe("提前截止");
        var buyerDashboard = await buyers.GetDashboard();
        buyerDashboard.Awarded.ShouldBe(1);
        buyerDashboard.Closed.ShouldBe(1);
        buyerDashboard.Pending.ShouldBeEmpty();
        await Should.ThrowAsync<UserFriendlyException>(() =>
            buyers.Void(new VoidPurchaseInquiryInput { Id = inquiry.Id, Reason = "Already awarded" }));
        var archived = (await buyers.GetAwards(new QuoteSearchInput { LineId = line.Id })).Items.ShouldHaveSingleItem();
        archived.Decision.Id.ShouldBe(award.Id);

        LoginAsTenant("Default", "FactoryB");
        await Should.ThrowAsync<EntityNotFoundException>(() => quotes.ConfirmAward(new EntityDto(award.Id)));
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            quotes.GetAttachment(new EntityDto(secondVersion.Attachments.Single().Id)));

        LoginAsTenant("Default", "FactoryA");
        (await quotes.GetInvitations(new InquirySearchInput())).Items.Single(row => row.Id == inquiry.Id)
            .PendingAcceptanceCount.ShouldBe(1);
        (await quotes.GetInquiry(new EntityDto(inquiry.Id))).Lines.Single(row => row.Id == line.Id).Award.Id.ShouldBe(award.Id);
        (await quotes.ConfirmAward(new EntityDto(award.Id))).AcceptedByUserId.ShouldBe(AbpSession.UserId);
        (await quotes.GetInvitations(new InquirySearchInput())).Items.Single(row => row.Id == inquiry.Id)
            .PendingAcceptanceCount.ShouldBe(0);
        submit.ExpectedVersion = 2;
        await Should.ThrowAsync<UserFriendlyException>(() => quotes.Submit(submit));

        LoginAsDefaultTenantAdmin();
        var sealedInquiry = await buyers.Create(new CreatePurchaseInquiryInput
        {
            Title = "Sealed bids", ClosesAt = DateTimeOffset.UtcNow.AddDays(1), SealedBids = true,
            SupplierIds = [first.Id], Lines = [new CreateInquiryLineInput { ProductId = product.Id, Quantity = 10 }]
        });
        var sealedLineId = sealedInquiry.Lines.Single().Id;
        LoginAsTenant("Default", "FactoryA");
        submit.LineId = sealedLineId;
        submit.ExpectedVersion = 0;
        var sealedQuote = await quotes.Submit(submit);
        LoginAsDefaultTenantAdmin();
        var sealedView = await buyers.Get(new EntityDto(sealedInquiry.Id));
        sealedView.Lines.Single().Invitations.Single().Quote.ShouldBeNull();
        await Should.ThrowAsync<UserFriendlyException>(() => buyers.GetComparison(new EntityDto(sealedLineId)));
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            buyers.GetAttachment(new EntityDto(sealedQuote.Attachments.Single().Id)));
        await Should.ThrowAsync<EntityNotFoundException>(() => buyers.GetQuoteVersions(new EntityDto(sealedQuote.Id)));

        LoginAsTenant("Default", "FactoryA");
        (await quotes.Withdraw(new QuoteVersionInput { LineId = sealedLineId, ExpectedVersion = 1 }))
            .IsWithdrawn.ShouldBeTrue();
        (await quotes.GetInvitations(new InquirySearchInput())).Items.Single(item => item.Id == sealedInquiry.Id)
            .QuotedLineCount.ShouldBe(0);
        await quotes.Decline(new EntityDto(sealedLineId));
        (await quotes.GetInquiry(new EntityDto(sealedInquiry.Id))).Lines.Single().Invitations.Single()
            .DeclinedAt.ShouldNotBeNull();

        LoginAsDefaultTenantAdmin();
        var voided = await buyers.Void(new VoidPurchaseInquiryInput { Id = sealedInquiry.Id, Reason = "Requirement cancelled" });
        voided.VoidedAt.ShouldNotBeNull();
        voided.VoidReason.ShouldBe("Requirement cancelled");
        LoginAsTenant("Default", "FactoryA");
        (await quotes.GetInquiry(new EntityDto(sealedInquiry.Id))).VoidedAt.ShouldNotBeNull();
        (await quotes.GetHistory(new InquirySearchInput())).Items.Any(row => row.Id == sealedQuote.Id).ShouldBeTrue();

        LoginAsDefaultTenantAdmin();
        var shaft = await Resolve<IProductAppService>().CreateAsync(new CreateProductDto
        {
            Name = "Drive shaft", Material = "Steel", Specification = "30 mm", Unit = "件"
        });
        var multi = await buyers.Create(new CreatePurchaseInquiryInput
        {
            Title = "Two product sheet", ClosesAt = DateTimeOffset.UtcNow.AddDays(1), SupplierIds = [first.Id],
            Lines = [new CreateInquiryLineInput { ProductId = product.Id, Quantity = 2 },
                     new CreateInquiryLineInput { ProductId = shaft.Id, Quantity = 3 }]
        });
        LoginAsTenant("Default", "FactoryA");
        var sheet = new SubmitQuoteSheetInput
        {
            Lines = multi.Lines.Select(line => new SubmitSupplierQuoteInput
            {
                LineId = line.Id, Unit = line.Unit, NetPrice = line.Quantity, Scope = "包工包料",
                DeliveryDate = DateTime.UtcNow.Date.AddDays(1), ValidUntil = DateTimeOffset.UtcNow.AddDays(2)
            }).ToList()
        };
        var invalid = sheet.Lines[1];
        invalid.ValidUntil = DateTimeOffset.UtcNow.AddDays(-1);
        await Should.ThrowAsync<UserFriendlyException>(() => quotes.SubmitSheet(sheet));
        (await quotes.GetInquiry(new EntityDto(multi.Id))).Lines.All(l => l.Invitations.Single().Quote == null).ShouldBeTrue();
        invalid.ValidUntil = DateTimeOffset.UtcNow.AddDays(2);
        var submittedSheet = await quotes.SubmitSheet(sheet);
        submittedSheet.Count.ShouldBe(2);
        (await quotes.GetQuoteSheet(new EntityDto(submittedSheet[0].Id))).Count.ShouldBe(2);
        LoginAsTenant("Default", "FactoryB");
        await Should.ThrowAsync<EntityNotFoundException>(() => quotes.GetQuoteSheet(new EntityDto(submittedSheet[0].Id)));
        await Should.ThrowAsync<EntityNotFoundException>(() => quotes.SubmitSheet(sheet));
        LoginAsTenant("Default", "FactoryA");
        var number = submittedSheet[0].QuoteNumber;
        submittedSheet.All(q => q.QuoteNumber == number && q.Version == 1).ShouldBeTrue();
        sheet.Lines.ForEach(item => item.ExpectedVersion = 1);
        var updatedSheet = await quotes.SubmitSheet(sheet);
        updatedSheet.All(q => q.QuoteNumber == number && q.Version == 2).ShouldBeTrue();
        await Should.ThrowAsync<UserFriendlyException>(() => quotes.SubmitSheet(sheet));
        LoginAsDefaultTenantAdmin();
        foreach (var item in updatedSheet)
            (await buyers.GetComparison(new EntityDto(item.LineId))).Single().Id.ShouldBe(item.Id);
    }
}
