using System.ComponentModel.DataAnnotations;
using Abp.Authorization.Users;

namespace CustomerBot.Configuration.Host.Dto;

public class SendTestEmailInput
{
    [Required, EmailAddress]
    [MaxLength(AbpUserBase.MaxEmailAddressLength)]
    public string EmailAddress { get; set; }
}

