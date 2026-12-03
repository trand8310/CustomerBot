using Abp.Auditing;
using System.ComponentModel.DataAnnotations;

namespace CustomerBot.Users.Dto;

public class ChangePasswordDto
{
    [DisableAuditing]
    [Required]
    public string CurrentPassword { get; set; }

    [DisableAuditing]
    [Required]
    public string NewPassword { get; set; }
}
