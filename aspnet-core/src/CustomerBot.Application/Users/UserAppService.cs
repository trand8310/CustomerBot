using Abp.Application.Services;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.IdentityFramework;
using Abp.Linq.Extensions;
using Abp.Localization;
using Abp.Runtime.Session;
using Abp.UI;
using CustomerBot.Authorization;
using CustomerBot.Authorization.Roles;
using CustomerBot.Authorization.Users;
using CustomerBot.Roles.Dto;
using CustomerBot.Suppliers;
using CustomerBot.Users.Dto;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;

namespace CustomerBot.Users;

[AbpAuthorize(AppPermissions.Pages_Administration_Users)]
public class UserAppService : AsyncCrudAppService<User, UserDto, long, PagedUserResultRequestDto, CreateUserDto, UserDto>, IUserAppService
{
    private readonly UserManager _userManager;
    private readonly RoleManager _roleManager;
    private readonly IRepository<Role> _roleRepository;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IAbpSession _abpSession;
    private readonly LogInManager _logInManager;
    private readonly IRepository<Supplier> _suppliers;
    private readonly IRepository<SupplierMember> _supplierMembers;

    public UserAppService(
        IRepository<User, long> repository,
        UserManager userManager,
        RoleManager roleManager,
        IRepository<Role> roleRepository,
        IPasswordHasher<User> passwordHasher,
        IAbpSession abpSession,
        LogInManager logInManager,
        IRepository<Supplier> suppliers,
        IRepository<SupplierMember> supplierMembers)
        : base(repository)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _roleRepository = roleRepository;
        _passwordHasher = passwordHasher;
        _abpSession = abpSession;
        _logInManager = logInManager;
        _suppliers = suppliers;
        _supplierMembers = supplierMembers;
    }

    public override async Task<PagedResultDto<UserDto>> GetAllAsync(PagedUserResultRequestDto input)
    {
        var result = await base.GetAllAsync(input);
        await LoadSupplierAccounts(result.Items);
        return result;
    }

    public override async Task<UserDto> GetAsync(EntityDto<long> input)
    {
        var result = await base.GetAsync(input);
        await LoadSupplierAccounts(new[] { result });
        return result;
    }

    private async Task LoadSupplierAccounts(IReadOnlyCollection<UserDto> users)
    {
        if (users.Count == 0) return;

        var ids = users.Select(user => user.Id).ToArray();
        var tenantId = AbpSession.TenantId;
        var primaryAccounts = await _suppliers.GetAll()
            .Where(supplier => supplier.TenantId == tenantId &&
                supplier.AccountUserId.HasValue && ids.Contains(supplier.AccountUserId.Value))
            .ToDictionaryAsync(supplier => supplier.AccountUserId.Value, supplier => new UserSupplierAccountDto
            {
                SupplierId = supplier.Id,
                SupplierName = supplier.Name,
                IsPrimary = true
            });

        var memberAccounts = await _supplierMembers.GetAll()
            .Where(member => member.TenantId == tenantId && ids.Contains(member.UserId) &&
                member.Supplier.TenantId == tenantId && !member.Supplier.IsDeleted)
            .Select(member => new
            {
                member.UserId,
                Account = new UserSupplierAccountDto
                {
                    SupplierId = member.SupplierId,
                    SupplierName = member.Supplier.Name,
                    PrimaryUserName = member.Supplier.AccountUser == null ||
                        member.Supplier.AccountUser.IsDeleted || member.Supplier.AccountUser.TenantId != tenantId
                        ? null : member.Supplier.AccountUser.UserName
                }
            })
            .ToDictionaryAsync(member => member.UserId, member => member.Account);

        foreach (var user in users)
        {
            if (primaryAccounts.TryGetValue(user.Id, out var primary))
                user.SupplierAccount = primary;
            else if (memberAccounts.TryGetValue(user.Id, out var member))
                user.SupplierAccount = member;
        }
    }

    public override async Task<UserDto> CreateAsync(CreateUserDto input)
    {
        CheckCreatePermission();

        var user = ObjectMapper.Map<User>(input);

        user.TenantId = AbpSession.TenantId;
        user.IsEmailConfirmed = true;

        await _userManager.InitializeOptionsAsync(AbpSession.TenantId);

        CheckErrors(await _userManager.CreateAsync(user, input.Password));

        if (input.RoleNames != null)
        {
            CheckErrors(await _userManager.SetRolesAsync(user, input.RoleNames));
        }

        CurrentUnitOfWork.SaveChanges();

        return MapToEntityDto(user);
    }

    public override async Task<UserDto> UpdateAsync(UserDto input)
    {
        CheckUpdatePermission();

        var user = await _userManager.GetUserByIdAsync(input.Id);

        MapToEntity(input, user);

        CheckErrors(await _userManager.UpdateAsync(user));

        if (input.RoleNames != null)
        {
            CheckErrors(await _userManager.SetRolesAsync(user, input.RoleNames));
        }

        return await GetAsync(input);
    }

    public override async Task DeleteAsync(EntityDto<long> input)
    {
        var user = await _userManager.GetUserByIdAsync(input.Id);
        await _userManager.DeleteAsync(user);
    }

    [AbpAuthorize(AppPermissions.Pages_Administration_Users_Activation)]
    public async Task Activate(EntityDto<long> user)
    {
        await Repository.UpdateAsync(user.Id, async (entity) =>
        {
            entity.IsActive = true;
        });
    }

    [AbpAuthorize(AppPermissions.Pages_Administration_Users_Activation)]
    public async Task DeActivate(EntityDto<long> user)
    {
        await Repository.UpdateAsync(user.Id, async (entity) =>
        {
            entity.IsActive = false;
        });
    }

    public async Task<ListResultDto<RoleDto>> GetRoles()
    {
        var roles = await _roleRepository.GetAllListAsync();
        return new ListResultDto<RoleDto>(ObjectMapper.Map<List<RoleDto>>(roles));
    }
    [AbpAuthorize]
    public async Task ChangeLanguage(ChangeUserLanguageDto input)
    {
        await SettingManager.ChangeSettingForUserAsync(
            AbpSession.ToUserIdentifier(),
            LocalizationSettingNames.DefaultLanguage,
            input.LanguageName
        );
    }

    protected override User MapToEntity(CreateUserDto createInput)
    {
        var user = ObjectMapper.Map<User>(createInput);
        user.Name = createInput.Name.Trim();
        user.SetNormalizedNames();
        return user;
    }

    protected override void MapToEntity(UserDto input, User user)
    {
        var name = input.Name.Trim();
        var retainLegacyName = name == user.GetDisplayName();
        var storedName = user.Name;
        ObjectMapper.Map(input, user);
        user.Name = retainLegacyName ? storedName : name;
        if (!retainLegacyName) user.Surname = string.Empty;
        user.SetNormalizedNames();
    }

    protected override UserDto MapToEntityDto(User user)
    {
        var roleIds = user.Roles.Select(x => x.RoleId).ToArray();

        var roles = _roleManager.Roles.Where(r => roleIds.Contains(r.Id)).Select(r => r.NormalizedName);

        var userDto = base.MapToEntityDto(user);
        userDto.Name = userDto.FullName = user.GetDisplayName();
        userDto.RoleNames = roles.ToArray();

        return userDto;
    }

    protected override IQueryable<User> CreateFilteredQuery(PagedUserResultRequestDto input)
    {
        return Repository.GetAllIncluding(x => x.Roles)
            .WhereIf(!input.Keyword.IsNullOrWhiteSpace(), x => x.UserName.Contains(input.Keyword) ||
                x.Name.Contains(input.Keyword) || x.Surname.Contains(input.Keyword) ||
                (x.Surname + x.Name).Contains(input.Keyword) ||
                (x.Name + " " + x.Surname).Contains(input.Keyword) ||
                x.EmailAddress.Contains(input.Keyword))
            .WhereIf(input.IsActive.HasValue, x => x.IsActive == input.IsActive);
    }

    protected override async Task<User> GetEntityByIdAsync(long id)
    {
        var user = await Repository.GetAllIncluding(x => x.Roles).FirstOrDefaultAsync(x => x.Id == id);

        if (user == null)
        {
            throw new EntityNotFoundException(typeof(User), id);
        }

        return user;
    }

    protected override IQueryable<User> ApplySorting(IQueryable<User> query, PagedUserResultRequestDto input)
    {
        return query.OrderBy(input.Sorting);
    }

    protected virtual void CheckErrors(IdentityResult identityResult)
    {
        identityResult.CheckErrors(LocalizationManager);
    }

    public async Task<bool> ChangePassword(ChangePasswordDto input)
    {
        await _userManager.InitializeOptionsAsync(AbpSession.TenantId);

        var user = await _userManager.FindByIdAsync(AbpSession.GetUserId().ToString());
        if (user == null)
        {
            throw new Exception("There is no current user!");
        }

        if (await _userManager.CheckPasswordAsync(user, input.CurrentPassword))
        {
            CheckErrors(await _userManager.ChangePasswordAsync(user, input.NewPassword));
        }
        else
        {
            CheckErrors(IdentityResult.Failed(new IdentityError
            {
                Description = "Incorrect password."
            }));
        }

        return true;
    }

    public async Task<bool> ResetPassword(ResetPasswordDto input)
    {
        if (_abpSession.UserId == null)
        {
            throw new UserFriendlyException("Please log in before attempting to reset password.");
        }

        var currentUser = await _userManager.GetUserByIdAsync(_abpSession.GetUserId());
        var loginAsync = await _logInManager.LoginAsync(currentUser.UserName, input.AdminPassword, shouldLockout: false);
        if (loginAsync.Result != AbpLoginResultType.Success)
        {
            throw new UserFriendlyException("Your 'Admin Password' did not match the one on record.  Please try again.");
        }

        if (currentUser.IsDeleted || !currentUser.IsActive)
        {
            return false;
        }

        var roles = await _userManager.GetRolesAsync(currentUser);
        if (!roles.Contains(StaticRoleNames.Tenants.Admin))
        {
            throw new UserFriendlyException("Only administrators may reset passwords.");
        }

        var user = await _userManager.GetUserByIdAsync(input.UserId);
        if (user != null)
        {
            user.Password = _passwordHasher.HashPassword(user, input.NewPassword);
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        return true;
    }
}

