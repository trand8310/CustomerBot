using Abp.Auditing;
using CustomerBot.Configuration.Dto;

namespace CustomerBot.Configuration.Tenants.Dto;

public class TenantEmailSettingsEditDto : EmailSettingsEditDto
{
    public bool UseHostDefaultEmailSettings { get; set; }
}

