using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace CustomerBot.Authentication.Captcha;

public sealed class LoginCaptcha(ILoginCaptchaStore store, int? tenantId, Guid? clientId)
{
    public const int RequiredError = 31001;
    public const int InvalidError = 31002;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(15);
    // The hash tag keeps both counters in the same Redis cluster slot.
    private readonly string _prefix = "CustomerBot:{login:" + (tenantId?.ToString() ?? "host") + "}:";
    private string Browser => clientId.HasValue ? _prefix + "browser:" + clientId.Value.ToString("N") : null;
    private string Account(string name) => _prefix + "name:" + Hash(name.Trim().Normalize().ToUpperInvariant());
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public async Task<byte[]> IssueAsync()
    {
        var code = CaptchaImage.NewCode();
        var image = CaptchaImage.Render(code);
        await store.PutAsync(Browser + ":code", Hash(Browser + code), CodeLifetime);
        return image;
    }

    public async Task<int> BeginAsync(string mode, string name, string code)
    {
        if (mode == "disabled") return 1;
        var verified = false;
        if (!string.IsNullOrWhiteSpace(code) && Browser != null)
        {
            var proof = await store.TakeAsync(Browser + ":code");
            if (proof == null || proof != Hash(Browser + code.Trim().ToUpperInvariant())) return InvalidError;
            verified = true;
        }
        if (mode == "enabled") return verified ? 2 : RequiredError;
        var attempt = await store.ReserveAsync(Account(name), Browser, verified, FailureWindow);
        return attempt == 0 ? RequiredError : attempt;
    }

    public Task SucceededAsync(string name) => store.ResetAsync(Account(name), Browser);
}
