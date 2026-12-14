using Abp.Auditing;
using Abp.Authorization.Users;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Models.TokenAuth
{
    public class LoginCaptchaInput
    {
        public System.Guid ClientId { get; set; }
    }

    public class AuthenticateModel
    {
        [Required]
        [StringLength(AbpUserBase.MaxEmailAddressLength)]
        public string UserNameOrEmailAddress { get; set; }

        [Required]
        [StringLength(AbpUserBase.MaxPlainPasswordLength)]
        [DisableAuditing]
        public string Password { get; set; }

        public bool RememberClient { get; set; }

        public System.Guid? CaptchaClientId { get; set; }

        [StringLength(16)]
        [DisableAuditing]
        public string CaptchaCode { get; set; }
    }
}
