using System.ComponentModel.DataAnnotations;
using CustomerBot.Debugging;

namespace CustomerBot.Configuration.Dto;

public class LoginAndEmailSettingsDto
{
    public string LoginCaptchaMode { get; set; }
    public EmailSettingsEditDto Email { get; set; }
    public bool CanSendTest => Email != null && !DebugHelper.IsDebug;
}

public class CaptchaModeInput
{
    [Required, RegularExpression("^(disabled|enabled|auto)$")]
    public string Mode { get; set; }
}
