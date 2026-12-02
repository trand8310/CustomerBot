using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Abp.Auditing;
using Abp.Domain.Repositories;
using Abp.IdentityFramework;
using Abp.Timing;
using Abp.UI;
using CustomerBot.Authorization.Users;
using CustomerBot.Suppliers.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Suppliers;

public class SupplierAccountActivationAppService : CustomerBotAppServiceBase, ISupplierAccountActivationAppService
{
    internal const string SupplierRole = "Supplier";
    private readonly IRepository<Supplier> _suppliers;

    private readonly IRepository<SupplierMember> _members;

    public SupplierAccountActivationAppService(IRepository<Supplier> suppliers, IRepository<SupplierMember> members)
    {
        _suppliers = suppliers;
        _members = members;
    }

    [DisableAuditing]
    public async Task Activate(ActivateSupplierAccountInput input)
    {
        using (CurrentUnitOfWork.SetTenantId(input.TenantId))
        {
            var hash = HashToken(input.Token);
            var supplier = await _suppliers.GetAllIncluding(row => row.AccountUser).SingleOrDefaultAsync(row =>
                row.TenantId == input.TenantId && row.ActivationHash == hash);
            var member = supplier == null
                ? await _members.GetAllIncluding(row => row.User, row => row.Supplier).SingleOrDefaultAsync(row =>
                    row.TenantId == input.TenantId && row.ActivationHash == hash &&
                    row.Supplier.TenantId == input.TenantId && !row.Supplier.IsDeleted)
                : null;
            var user = supplier?.AccountUser ?? member?.User;
            var expires = supplier?.ActivationExpiresAt ?? member?.ActivationExpiresAt;
            if (user == null || user.TenantId != input.TenantId || expires == null || expires <= Clock.Now ||
                !await UserManager.IsInRoleAsync(user, SupplierRole))
                throw new UserFriendlyException("激活链接无效或已过期。");

            // Consume the token under the same transaction before changing the password.
            if (supplier != null)
            {
                supplier.ActivationHash = null;
                supplier.ActivationExpiresAt = null;
            }
            else
            {
                member.ActivationHash = null;
                member.ActivationExpiresAt = null;
            }
            try
            {
                await CurrentUnitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new UserFriendlyException("激活链接无效或已过期。");
            }

            await UserManager.InitializeOptionsAsync(input.TenantId);
            var resetToken = await UserManager.GeneratePasswordResetTokenAsync(user);
            (await UserManager.ResetPasswordAsync(user, resetToken, input.Password)).CheckErrors(LocalizationManager);
            user.IsEmailConfirmed = true;
            user.IsActive = true;
            (await UserManager.UpdateAsync(user)).CheckErrors(LocalizationManager);
        }
    }

    internal static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
}
