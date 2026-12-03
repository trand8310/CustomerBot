using Abp.Authorization.Users;
using Abp.Extensions;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CustomerBot.Authorization.Users;

public class User : AbpUser<User>
{
    public const string DefaultPassword = "123qwe";
    public virtual Guid? ProfilePictureId { get; set; }
    public virtual bool ShouldChangePasswordOnNextLogin { get; set; }

    // ABP requires a non-null surname column. New accounts store the complete name in Name.
    public User()
    {
        Surname = string.Empty;
    }

    public string GetDisplayName()
    {
        var name = Name?.Trim() ?? string.Empty;
        var legacySurname = Surname?.Trim();
        if (string.IsNullOrEmpty(legacySurname) || legacySurname == "供应商" ||
            string.Equals(name, legacySurname, StringComparison.OrdinalIgnoreCase))
            return name;
        if (name.Length == 0) return legacySurname;
        if (Regex.IsMatch(name, @"^[㐀-鿿]+$") &&
            Regex.IsMatch(legacySurname, @"^[㐀-鿿]+$"))
            return legacySurname + name;
        return name + " " + legacySurname;
    }

    public static string CreateRandomPassword()
    {
        return Guid.NewGuid().ToString("N").Truncate(16);
    }

    public static User CreateTenantAdminUser(int tenantId, string emailAddress)
    {
        var user = new User
        {
            TenantId = tenantId,
            UserName = AdminUserName,
            Name = AdminUserName,
            EmailAddress = emailAddress,
            Roles = new List<UserRole>()
        };

        user.SetNormalizedNames();

        return user;
    }
}
