using Abp.Authorization;
using Abp.Localization;
using Abp.MultiTenancy;

namespace CustomerBot.Authorization;

public class CustomerBotAuthorizationProvider : AuthorizationProvider
{
    public override void SetPermissions(IPermissionDefinitionContext context)
    {
        context.CreatePermission(PermissionNames.Pages_Users, L("Users"));
        context.CreatePermission(PermissionNames.Pages_Users_Activation, L("UsersActivation"));
        context.CreatePermission(PermissionNames.Pages_Products, L("Products"));
        context.CreatePermission(PermissionNames.Pages_Suppliers, L("Suppliers"));
        context.CreatePermission(PermissionNames.Pages_PurchaseInquiries, L("PurchaseInquiries"));
        context.CreatePermission(PermissionNames.Pages_Roles, L("Roles"));
        context.CreatePermission(PermissionNames.Pages_Tenants, L("Tenants"), multiTenancySides: MultiTenancySides.Host);
    }

    private static ILocalizableString L(string name)
    {
        return new LocalizableString(name, CustomerBotConsts.LocalizationSourceName);
    }
}
