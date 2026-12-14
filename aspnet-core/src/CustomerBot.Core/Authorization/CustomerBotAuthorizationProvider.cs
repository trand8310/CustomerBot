using Abp.Authorization;
using Abp.Localization;
using Abp.MultiTenancy;

namespace CustomerBot.Authorization;

public class CustomerBotAuthorizationProvider : AuthorizationProvider
{
    public override void SetPermissions(IPermissionDefinitionContext context)
    {
        context.CreatePermission(AppPermissions.Pages_Administration_Users, L("Users"));
        context.CreatePermission(AppPermissions.Pages_Administration_Users_Activation, L("UsersActivation"));

        context.CreatePermission(AppPermissions.Pages_Administration_Products, L("Products"));
        context.CreatePermission(AppPermissions.Pages_Administration_Suppliers, L("Suppliers"));
        context.CreatePermission(AppPermissions.Pages_Administration_PurchaseInquiries, L("PurchaseInquiries"));

        context.CreatePermission(AppPermissions.Pages_Administration_Roles, L("Roles"));
        context.CreatePermission(AppPermissions.Pages_Administration_Host_Settings, L("SystemSettings"),
            multiTenancySides: MultiTenancySides.Host);
        context.CreatePermission(AppPermissions.Pages_Administration_Tenant_Settings, L("SystemSettings"),
            multiTenancySides: MultiTenancySides.Tenant);
        context.CreatePermission(AppPermissions.Pages_Tenants, L("Tenants"), multiTenancySides: MultiTenancySides.Host);
    }

    private static ILocalizableString L(string name)
    {
        return new LocalizableString(name, CustomerBotConsts.LocalizationSourceName);
    }
}
