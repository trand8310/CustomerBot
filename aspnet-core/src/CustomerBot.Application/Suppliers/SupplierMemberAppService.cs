using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Authorization.Users;
using Abp.Domain.Repositories;
using Abp.IdentityFramework;
using Abp.Runtime.Session;
using Abp.Timing;
using Abp.UI;
using CustomerBot.Authorization.Roles;
using CustomerBot.Authorization.Users;
using CustomerBot.Suppliers.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Suppliers;

[AbpAuthorize]
public class SupplierMemberAppService : CustomerBotAppServiceBase, ISupplierMemberAppService
{
    private readonly IRepository<Supplier> _suppliers;
    private readonly IRepository<SupplierMember> _members;
    private readonly RoleManager _roles;

    public SupplierMemberAppService(IRepository<Supplier> suppliers, IRepository<SupplierMember> members, RoleManager roles)
    {
        _suppliers = suppliers;
        _members = members;
        _roles = roles;
    }

    public async Task<SupplierAccessDto> GetMyAccess()
    {
        var user = await GetCurrentUserAsync();
        if (user.TenantId != AbpSession.TenantId || !user.IsActive ||
            !await UserManager.IsInRoleAsync(user, SupplierAccountActivationAppService.SupplierRole))
            return null;

        var tenantId = AbpSession.TenantId;
        var managed = await _suppliers.GetAll().FirstOrDefaultAsync(row =>
            row.TenantId == tenantId && row.AccountUserId == user.Id);
        if (managed != null)
            return new SupplierAccessDto { SupplierId = managed.Id, SupplierName = managed.Name, IsManager = true, CanQuote = true, PrimaryUserName = user.UserName };

        return await _members.GetAll().Where(row => row.TenantId == tenantId && row.UserId == user.Id &&
                row.Supplier.TenantId == tenantId && !row.Supplier.IsDeleted)
            .Select(row => new SupplierAccessDto
            {
                SupplierId = row.SupplierId,
                SupplierName = row.Supplier.Name,
                CanQuote = row.CanQuote,
                PrimaryUserName = row.Supplier.AccountUser == null ||
                    row.Supplier.AccountUser.IsDeleted || row.Supplier.AccountUser.TenantId != tenantId
                    ? null : row.Supplier.AccountUser.UserName
            }).SingleOrDefaultAsync();
    }

    public async Task<List<SupplierMemberDto>> GetMembers()
    {
        var access = await RequireManager();
        var rows = await Members(access.SupplierId).OrderBy(row => row.User.UserName).ToListAsync();
        return rows.Select(row => ToDto(row)).ToList();
    }

    public async Task<SupplierMemberDto> Create(CreateSupplierMemberInput input)
    {
        var access = await RequireManager();
        var role = await _roles.FindByNameAsync(SupplierAccountActivationAppService.SupplierRole);
        if (role == null || role.TenantId != AbpSession.TenantId)
            throw new UserFriendlyException("当前租户未配置 Supplier 角色。");
      
        if ((await _roles.GetGrantedPermissionsAsync(role)).Count > 0)
            throw new UserFriendlyException("Supplier 角色包含后台管理权限，请联系采购方调整角色后再添加成员。");

        var accountName = input.UserName.Trim();
        var loginName = $"{access.PrimaryUserName}.{accountName}";
        if (loginName.Length > AbpUserBase.MaxUserNameLength)
            throw new UserFriendlyException("子账号名称过长。");

        var normalizedAccount = UserManager.NormalizeName(accountName);
        var normalizedLogin = UserManager.NormalizeName(loginName);
        var previousLogin = UserManager.NormalizeName(FormattableString.Invariant($"S{access.SupplierId}.{accountName}"));
        if (await Members(access.SupplierId).AnyAsync(row => row.User.NormalizedUserName == normalizedAccount ||
                row.User.NormalizedUserName == normalizedLogin || row.User.NormalizedUserName == previousLogin))
            throw new UserFriendlyException("本厂已存在同名子账号。");

        var directCreation = !string.IsNullOrEmpty(input.InitialPassword);
        var user = new User
        {
            TenantId = AbpSession.TenantId,
            UserName = loginName,
            Name = input.Name.Trim(),
            EmailAddress = input.EmailAddress.Trim(),
            IsActive = directCreation,
            IsEmailConfirmed = directCreation
        };
        await UserManager.InitializeOptionsAsync(user.TenantId);
        var initialPassword = directCreation
            ? input.InitialPassword
            : "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        CheckErrors(await UserManager.CreateAsync(user, initialPassword));
        CheckErrors(await UserManager.AddToRoleAsync(user, role.Name));

        var member = new SupplierMember
        {
            TenantId = user.TenantId,
            SupplierId = access.SupplierId,
            User = user,
            CanQuote = input.CanQuote
        };
        var token = directCreation ? null : IssueActivation(member);
        await _members.InsertAsync(member);
        await CurrentUnitOfWork.SaveChangesAsync();
        return ToDto(member, token);
    }

    public async Task<SupplierMemberDto> Update(UpdateSupplierMemberInput input)
    {
        var member = await GetMember(input.Id);
        if (input.IsActive && member.ActivationHash != null)
            throw new UserFriendlyException("请先由成员通过激活链接设置密码。");

        member.CanQuote = input.CanQuote;
        if (member.User.IsActive != input.IsActive)
        {
            member.User.IsActive = input.IsActive;
            CheckErrors(await UserManager.UpdateAsync(member.User));
        }
        await CurrentUnitOfWork.SaveChangesAsync();
        return ToDto(member);
    }

    public async Task<SupplierMemberDto> RenewActivation(EntityDto input)
    {
        var member = await GetMember(input.Id);
        if (member.ActivationHash == null || member.User.IsActive)
            throw new UserFriendlyException("只有待激活的成员可重新生成链接。");
        var token = IssueActivation(member);
        await CurrentUnitOfWork.SaveChangesAsync();
        return ToDto(member, token);
    }

    private async Task<SupplierAccessDto> RequireManager()
    {
        var access = await GetMyAccess();
        if (access?.IsManager != true)
            throw new AbpAuthorizationException("仅厂商管理员可以管理本厂成员。");
        return access;
    }

    private IQueryable<SupplierMember> Members(int supplierId) =>
        _members.GetAllIncluding(row => row.User).Where(row => row.SupplierId == supplierId &&
            row.TenantId == AbpSession.TenantId && row.User.TenantId == AbpSession.TenantId && !row.User.IsDeleted);

    private async Task<SupplierMember> GetMember(int id) =>
        await Members((await RequireManager()).SupplierId).FirstOrDefaultAsync(row => row.Id == id)
            ?? throw new UserFriendlyException("成员不存在。");

    private static string IssueActivation(SupplierMember member)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        member.ActivationHash = SupplierAccountActivationAppService.HashToken(token);
        member.ActivationExpiresAt = Clock.Now.AddDays(1);
        return token;
    }

    private static SupplierMemberDto ToDto(SupplierMember row, string token = null) => new()
    {
        Id = row.Id,
        Name = row.User.GetDisplayName(),
        UserName = row.User.UserName,
        EmailAddress = row.User.EmailAddress,
        CanQuote = row.CanQuote,
        IsActive = row.User.IsActive,
        ActivationPending = row.ActivationHash != null,
        ActivationToken = token,
        ActivationTenantId = token == null ? null : row.TenantId
    };
}
