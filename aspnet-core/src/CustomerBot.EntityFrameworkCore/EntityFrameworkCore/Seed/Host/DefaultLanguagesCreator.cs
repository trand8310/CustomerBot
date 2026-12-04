using Abp.Localization;
using Abp.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;

namespace CustomerBot.EntityFrameworkCore.Seed.Host;

public class DefaultLanguagesCreator
{
    public static List<ApplicationLanguage> InitialLanguages => GetInitialLanguages();

    private readonly CustomerBotDbContext _context;

    private static List<ApplicationLanguage> GetInitialLanguages()
    {
        var tenantId = CustomerBotConsts.MultiTenancyEnabled ? null : (int?)MultiTenancyConsts.DefaultTenantId;
        return new List<ApplicationLanguage>
        {
            new ApplicationLanguage(tenantId, "en", "English", "famfamfam-flags us"),
            new ApplicationLanguage(tenantId, "zh-Hans", "简体中文", "famfamfam-flags cn"),
            new ApplicationLanguage(tenantId, "zh-Hant", "繁體中文", "famfamfam-flags tw"),
            new ApplicationLanguage(tenantId, "ja", "日本語", "famfamfam-flags jp"),
            new ApplicationLanguage(tenantId, "ko", "한국어", "famfamfam-flags kr"),
        };
    }

    public DefaultLanguagesCreator(CustomerBotDbContext context)
    {
        _context = context;
    }

    public void Create()
    {
        CreateLanguages();
    }

    private void CreateLanguages()
    {
        foreach (var language in InitialLanguages)
        {
            AddLanguageIfNotExists(language);
        }
    }

    private void AddLanguageIfNotExists(ApplicationLanguage language)
    {
        if (_context.Languages.IgnoreQueryFilters().Any(l => l.TenantId == language.TenantId && l.Name == language.Name))
        {
            return;
        }

        _context.Languages.Add(language);
        _context.SaveChanges();
    }
}
