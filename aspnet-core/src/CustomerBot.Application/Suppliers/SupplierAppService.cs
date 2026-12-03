using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.IdentityFramework;
using Abp.Timing;
using Abp.UI;
using CustomerBot.Authorization.Roles;
using CustomerBot.Authorization.Users;
using Microsoft.EntityFrameworkCore;
using Abp.Authorization;
using Abp.Domain.Repositories;
using CustomerBot.Authorization;
using CustomerBot.Catalog;
using CustomerBot.Catalog.Dto;
using CustomerBot.Suppliers.Dto;

namespace CustomerBot.Suppliers;

[AbpAuthorize(AppPermissions.Pages_Administration_Suppliers)]
public class SupplierAppService : CatalogAppServiceBase<Supplier, SupplierDto, CreateSupplierDto>, ISupplierAppService
{
    private readonly UserManager _users;
    private readonly RoleManager _roles;
    private readonly IRepository<SupplierMember> _members;

    public SupplierAppService(IRepository<Supplier> repository, UserManager users, RoleManager roles,
        IRepository<SupplierMember> members) : base(repository)
    {
        _users = users;
        _roles = roles;
        _members = members;
    }

    public override async Task<SupplierDto> CreateAsync(CreateSupplierDto input)
    {
        CheckCreatePermission();
        var supplier = MapToEntity(input);
        var token = await LinkAccount(supplier, input.Account);
        await Repository.InsertAsync(supplier);
        await CurrentUnitOfWork.SaveChangesAsync();
        return AccountResult(supplier, token);
    }

    public override async Task<SupplierDto> UpdateAsync(SupplierDto input)
    {
        CheckUpdatePermission();
        var supplier = await GetEntityByIdAsync(input.Id);
        MapToEntity(input, supplier);
        var token = await LinkAccount(supplier, input.Account);
        await CurrentUnitOfWork.SaveChangesAsync();
        return AccountResult(supplier, token);
    }

    public override async Task DeleteAsync(EntityDto<int> input)
    {
        CheckDeletePermission();
        var supplier = await GetEntityByIdAsync(input.Id);
        if (await _members.GetAll().AnyAsync(row => row.SupplierId == supplier.Id && !row.User.IsDeleted))
            throw new UserFriendlyException("该厂商仍有成员账号，请先在账号管理中删除成员账号。");
        if (supplier.AccountUser != null)
            throw new UserFriendlyException("该厂商已绑定账号，请先在账号管理中删除该账号。");
        await Repository.DeleteAsync(supplier);
    }

    protected override IQueryable<Supplier> CreateFilteredQuery(CatalogListInput input) =>
        Filter(Repository.GetAllIncluding(row => row.AccountUser)
            .Where(row => row.TenantId == AbpSession.TenantId), input);

    protected override async Task<Supplier> GetEntityByIdAsync(int id)
    {
        var supplier = await Repository.GetAllIncluding(row => row.AccountUser)
            .FirstOrDefaultAsync(row => row.TenantId == AbpSession.TenantId && row.Id == id);
        return supplier ?? throw new Abp.Domain.Entities.EntityNotFoundException(typeof(Supplier), id);
    }

    protected override SupplierDto MapToEntityDto(Supplier supplier)
    {
        var dto = base.MapToEntityDto(supplier);
        dto.AccountUserName = supplier.AccountUser?.UserName;
        dto.AccountLinked = supplier.AccountUser != null;
        dto.ActivationPending = dto.AccountLinked && !supplier.AccountUser.IsActive && supplier.ActivationHash != null;
        return dto;
    }

    private SupplierDto AccountResult(Supplier supplier, string token)
    {
        var result = MapToEntityDto(supplier);
        result.ActivationToken = token;
        result.ActivationTenantId = token == null ? null : supplier.TenantId;
        return result;
    }

    private async Task<string> LinkAccount(Supplier supplier, SupplierAccountInput account)
    {
        if (account == null) return null;
        await PermissionChecker.AuthorizeAsync(AppPermissions.Pages_Administration_Users);
        if (supplier.AccountUser != null) throw new UserFriendlyException("该厂商已绑定账号。");

        var tenantId = AbpSession.TenantId;
        var userName = account.UserName?.Trim();
        if (string.IsNullOrEmpty(userName)) throw new UserFriendlyException("请输入登录名。");
        var role = await _roles.FindByNameAsync(SupplierAccountActivationAppService.SupplierRole);
        if (role == null || role.TenantId != tenantId)
            throw new UserFriendlyException("请先在当前租户创建 Supplier 角色。");

        if (account.UseExisting)
        {
            var existing = await _users.FindByNameAsync(userName);
            if (existing == null || existing.TenantId != tenantId || !existing.IsActive ||
                !await _users.IsInRoleAsync(existing, role.Name))
                throw new UserFriendlyException("请选择当前租户已启用的 Supplier 账号。");
            if (await Repository.GetAll().AnyAsync(row => row.AccountUserId == existing.Id) ||
                await _members.GetAll().AnyAsync(row => row.UserId == existing.Id))
                throw new UserFriendlyException("该账号已绑定其他厂商。");
            supplier.AccountUser = existing;
            supplier.ActivationHash = null;
            supplier.ActivationExpiresAt = null;
            return null;
        }

        if (string.IsNullOrWhiteSpace(account.EmailAddress))
            throw new UserFriendlyException("请输入联系人邮箱。");
        var user = new User
        {
            TenantId = tenantId,
            UserName = userName,
            EmailAddress = account.EmailAddress.Trim(),
            Name = supplier.Contact,
            IsActive = false
        };
        await _users.InitializeOptionsAsync(tenantId);
        var initialPassword = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        (await _users.CreateAsync(user, initialPassword)).CheckErrors(LocalizationManager);
        (await _users.AddToRoleAsync(user, role.Name)).CheckErrors(LocalizationManager);
        supplier.AccountUser = user;
        return IssueActivation(supplier);
    }

    [AbpAuthorize(AppPermissions.Pages_Administration_Users)]
    public async Task<SupplierDto> RenewActivation(EntityDto<int> input)
    {
        var supplier = await GetEntityByIdAsync(input.Id);
        if (supplier.ActivationHash == null || supplier.AccountUser == null || supplier.AccountUser.IsActive)
            throw new UserFriendlyException("只有待激活的账号可以重新生成链接。");
        var token = IssueActivation(supplier);
        await CurrentUnitOfWork.SaveChangesAsync();
        return AccountResult(supplier, token);
    }

    private static string IssueActivation(Supplier supplier)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        supplier.ActivationHash = SupplierAccountActivationAppService.HashToken(token);
        supplier.ActivationExpiresAt = Clock.Now.AddDays(1);
        return token;
    }

    private static IQueryable<Supplier> Filter(IQueryable<Supplier> query, CatalogListInput input)
    {
        var keyword = input.Keyword?.Trim();
        return string.IsNullOrEmpty(keyword) ? query : query.Where(row =>
                row.Name.Contains(keyword) ||
                row.Contact.Contains(keyword) ||
                row.Phone.Contains(keyword) ||
                row.Capabilities.Contains(keyword) ||
                row.Terms.Contains(keyword));
    }
}
