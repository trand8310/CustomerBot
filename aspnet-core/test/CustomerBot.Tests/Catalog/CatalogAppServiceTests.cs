using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Entities;
using CustomerBot.Catalog.Dto;
using CustomerBot.Products;
using CustomerBot.Products.Dto;
using CustomerBot.Suppliers;
using CustomerBot.Suppliers.Dto;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Catalog;

public class CatalogAppServiceTests : CustomerBotTestBase
{
    [Fact]
    public async Task Product_changes_are_visible_only_in_the_owning_tenant()
    {
        var products = Resolve<IProductAppService>();
        var product = await products.CreateAsync(new CreateProductDto
        {
            Name = "Base plate", Material = "Q355B", Specification = "100x100", Unit = "kg", KgPerPiece = 2m
        });
        var id = new EntityDto<int>(product.Id);
        product.Material = "Q235B";
        await products.UpdateAsync(product);
        (await products.GetAsync(id)).Material.ShouldBe("Q235B");
        (await products.GetAllAsync(new CatalogListInput { Keyword = "Q235B" })).TotalCount.ShouldBe(1);

        LoginAsHostAdmin();
        (await products.GetAllAsync(new CatalogListInput())).TotalCount.ShouldBe(0);
        await Should.ThrowAsync<EntityNotFoundException>(() => products.DeleteAsync(id));

        LoginAsDefaultTenantAdmin();
        await products.DeleteAsync(id);
        (await products.GetAllAsync(new CatalogListInput())).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Supplier_contact_changes_are_searchable()
    {
        var suppliers = Resolve<ISupplierAppService>();
        var supplier = await suppliers.CreateAsync(new CreateSupplierDto
        {
            Name = "Steel works", Contact = "Sales", Phone = "10000", Capabilities = "Cutting"
        });
        supplier.Contact = "Purchasing";
        await suppliers.UpdateAsync(supplier);
        var results = await suppliers.GetAllAsync(new CatalogListInput { Keyword = "Purchasing" });
        results.Items.ShouldHaveSingleItem().Id.ShouldBe(supplier.Id);
        await suppliers.DeleteAsync(new EntityDto<int>(supplier.Id));
        (await suppliers.GetAllAsync(new CatalogListInput())).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Supplier_account_is_linked_and_activated_once()
    {
        var roles = Resolve<CustomerBot.Authorization.Roles.RoleManager>();
        var users = Resolve<CustomerBot.Authorization.Users.UserManager>();
        await WithUnitOfWorkAsync(async () =>
        {
            var role = new CustomerBot.Authorization.Roles.Role(AbpSession.TenantId, "Supplier", "Supplier");
            (await roles.CreateAsync(role)).Succeeded.ShouldBeTrue();
        });
        var suppliers = Resolve<ISupplierAppService>();
        var supplier = await suppliers.CreateAsync(new CreateSupplierDto
        {
            Name = "Steel works", Contact = "Sales", Phone = "10000", Capabilities = "Cutting",
            Account = new SupplierAccountInput { UserName = "S0002", EmailAddress = "s0002@example.com" }
        });
        supplier.AccountLinked.ShouldBeTrue();
        supplier.ActivationToken.ShouldNotBeNullOrEmpty();
        var lookup = await suppliers.GetAsync(new EntityDto<int>(supplier.Id));
        lookup.AccountUserName.ShouldBe("S0002");
        lookup.ActivationToken.ShouldBeNull();

        await WithUnitOfWorkAsync(async () =>
        {
            var user = await users.FindByNameAsync("S0002");
            user.IsActive.ShouldBeFalse();
            (await users.IsInRoleAsync(user, "Supplier")).ShouldBeTrue();
        });
        var activation = Resolve<ISupplierAccountActivationAppService>();
        var input = new ActivateSupplierAccountInput
        {
            TenantId = supplier.ActivationTenantId,
            Token = supplier.ActivationToken,
            Password = "Supplier123!"
        };
        var renewed = await suppliers.RenewActivation(new EntityDto<int>(supplier.Id));
        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() => activation.Activate(input));
        input.Token = renewed.ActivationToken;
        await activation.Activate(input);
        await WithUnitOfWorkAsync(async () =>
        {
            var user = await users.FindByNameAsync("S0002");
            user.IsActive.ShouldBeTrue();
            (await users.CheckPasswordAsync(user, input.Password)).ShouldBeTrue();
        });
        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() => activation.Activate(input));
    }

    [Fact]
    public async Task Supplier_managers_can_only_manage_their_own_members()
    {
        var tenantId = AbpSession.TenantId;
        var roles = Resolve<CustomerBot.Authorization.Roles.RoleManager>();
        await WithUnitOfWorkAsync(async () =>
        {
            var role = new CustomerBot.Authorization.Roles.Role(tenantId, "Supplier", "Supplier");
            (await roles.CreateAsync(role)).Succeeded.ShouldBeTrue();
        });
        var suppliers = Resolve<ISupplierAppService>();
        var activation = Resolve<ISupplierAccountActivationAppService>();
        async Task<SupplierDto> CreateSupplier(string login, string name)
        {
            var supplier = await suppliers.CreateAsync(new CreateSupplierDto
            {
                Name = name, Contact = "Sales", Phone = "10000", Capabilities = "Cutting",
                Account = new SupplierAccountInput { UserName = login, EmailAddress = login + "@example.com" }
            });
            await activation.Activate(new ActivateSupplierAccountInput
            {
                TenantId = tenantId, Token = supplier.ActivationToken, Password = "Supplier123!"
            });
            return supplier;
        }
        var first = await CreateSupplier("SupplierA", "Steel A");
        await CreateSupplier("SupplierB", "Steel B");
        var members = Resolve<ISupplierMemberAppService>();

        LoginAsTenant("Default", "SupplierA");
        (await members.GetMyAccess()).IsManager.ShouldBeTrue();
        var member = await members.Create(new CreateSupplierMemberInput
        {
            Name = "Quote agent", UserName = "QuoteA", EmailAddress = "quotea@example.com"
        });
        member.ActivationPending.ShouldBeTrue();
        member.UserName.ShouldBe("SupplierA.QuoteA");
        (await members.GetMembers()).ShouldHaveSingleItem().Id.ShouldBe(member.Id);

        var directMember = await members.Create(new CreateSupplierMemberInput
        {
            Name = "Direct agent", UserName = "QuoteDirect", EmailAddress = "direct@example.com",
            InitialPassword = "Direct123!", CanQuote = true
        });
        directMember.IsActive.ShouldBeTrue();
        directMember.ActivationPending.ShouldBeFalse();
        directMember.ActivationToken.ShouldBeNull();
        var users = Resolve<CustomerBot.Authorization.Users.UserManager>();
        await WithUnitOfWorkAsync(async () =>
        {
            var account = await users.FindByNameAsync(directMember.UserName);
            (await users.CheckPasswordAsync(account, "Direct123!")).ShouldBeTrue();
            (await users.IsInRoleAsync(account, "Supplier")).ShouldBeTrue();
        });

        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() => members.Create(new CreateSupplierMemberInput
        {
            Name = "Duplicate", UserName = " quotea ", EmailAddress = "duplicate@example.com"
        }));

        LoginAsTenant("Default", "SupplierB");
        (await members.GetMembers()).ShouldBeEmpty();
        var sameName = await members.Create(new CreateSupplierMemberInput
        {
            Name = "Another quote agent", UserName = "QuoteA", EmailAddress = "other-quote@example.com"
        });
        sameName.UserName.ShouldBe("SupplierB.QuoteA");
        await Should.ThrowAsync<Abp.UI.UserFriendlyException>(() =>
            members.Update(new UpdateSupplierMemberInput { Id = member.Id, CanQuote = true }));

        await activation.Activate(new ActivateSupplierAccountInput
        {
            TenantId = tenantId, Token = member.ActivationToken, Password = "Supplier123!"
        });
        LoginAsTenant("Default", member.UserName);
        var access = await members.GetMyAccess();
        access.SupplierId.ShouldBe(first.Id);
        access.IsManager.ShouldBeFalse();
        access.PrimaryUserName.ShouldBe("SupplierA");
        access.CanQuote.ShouldBeFalse();
        await Should.ThrowAsync<Abp.Authorization.AbpAuthorizationException>(() => members.GetMembers());

        LoginAsTenant("Default", "SupplierA");
        await members.Update(new UpdateSupplierMemberInput { Id = member.Id, CanQuote = true, IsActive = true });
        LoginAsTenant("Default", member.UserName);
        (await members.GetMyAccess()).CanQuote.ShouldBeTrue();

        LoginAsTenant("Default", "SupplierA");
        await members.Update(new UpdateSupplierMemberInput { Id = member.Id, CanQuote = true, IsActive = false });
        LoginAsTenant("Default", member.UserName);
        (await members.GetMyAccess()).ShouldBeNull();

        LoginAsDefaultTenantAdmin();
        var userDirectory = Resolve<CustomerBot.Users.IUserAppService>();
        var directoryPage = await userDirectory.GetAllAsync(
            new CustomerBot.Users.Dto.PagedUserResultRequestDto { MaxResultCount = 20 });
        var mainAccount = System.Linq.Enumerable.Single(directoryPage.Items, user => user.UserName == "SupplierA");
        mainAccount.SupplierAccount.IsPrimary.ShouldBeTrue();
        mainAccount.SupplierAccount.SupplierId.ShouldBe(first.Id);
        var childAccount = System.Linq.Enumerable.Single(directoryPage.Items, user => user.UserName == member.UserName);
        childAccount.SupplierAccount.IsPrimary.ShouldBeFalse();
        childAccount.SupplierAccount.PrimaryUserName.ShouldBe("SupplierA");
        var childDetail = await userDirectory.GetAsync(new EntityDto<long>(childAccount.Id));
        childDetail.SupplierAccount.SupplierName.ShouldBe("Steel A");
    }
}
