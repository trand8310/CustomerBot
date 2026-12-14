using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CustomerBot.Authentication.Captcha;
using Shouldly;
using Xunit;

namespace CustomerBot.Tests.Authentication;

public class LoginCaptchaTests
{
    [Fact]
    public async Task Modes_and_failure_window_are_enforced()
    {
        using var store = new MemoryLoginCaptchaStore();
        var id = Guid.NewGuid();
        var guard = new LoginCaptcha(store, 7, id);
        (await guard.BeginAsync("enabled", "abc", null)).ShouldBe(LoginCaptcha.RequiredError);
        (await guard.BeginAsync("auto", "abc", null)).ShouldBe(1);
        (await guard.BeginAsync("auto", "ABC", null)).ShouldBe(2);
        (await guard.BeginAsync("auto", "other", null)).ShouldBe(LoginCaptcha.RequiredError);
        (await new LoginCaptcha(store, 7, null).BeginAsync("auto", " abc ", null)).ShouldBe(LoginCaptcha.RequiredError);
        (await new LoginCaptcha(store, 8, id).BeginAsync("auto", "abc", null)).ShouldBe(1);
        (await guard.BeginAsync("disabled", "abc", null)).ShouldBe(1);
        (await guard.BeginAsync("auto", "abc", "ABCDE")).ShouldBe(LoginCaptcha.InvalidError);
        await guard.SucceededAsync("abc");
        (await guard.BeginAsync("auto", "ABC", null)).ShouldBe(1);
    }

    [Fact]
    public async Task A_challenge_is_a_single_use_image_even_when_the_answer_is_wrong()
    {
        using var store = new MemoryLoginCaptchaStore();
        var id = Guid.NewGuid();
        var guard = new LoginCaptcha(store, 7, id);
        var key = $"CustomerBot:{{login:7}}:browser:{id:N}";
        var proof = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key + "3AWT7")));
        await store.PutAsync(key + ":code", proof, TimeSpan.FromMinutes(2));
        (await guard.BeginAsync("enabled", "abc", "3awT7")).ShouldBe(2);
        (await guard.BeginAsync("enabled", "abc", "3AWT7")).ShouldBe(LoginCaptcha.InvalidError);
        await store.PutAsync(key + ":code", proof, TimeSpan.FromMinutes(2));
        (await guard.BeginAsync("enabled", "abc", "WRONG")).ShouldBe(LoginCaptcha.InvalidError);
        (await guard.BeginAsync("enabled", "abc", "3AWT7")).ShouldBe(LoginCaptcha.InvalidError);
        var image = await guard.IssueAsync();
        image.Take(4).ShouldBe(new byte[] {137, 80, 78, 71});
        (await guard.IssueAsync()).SequenceEqual(image).ShouldBeFalse();
    }

    [Fact]
    public async Task Atomic_memory_operations()
    {
        using var store = new MemoryLoginCaptchaStore();
        await CheckAtomicOperations(store);
    }

    internal static async Task CheckAtomicOperations(ILoginCaptchaStore store)
    {
        var account = "CustomerBot:{test:" + Guid.NewGuid().ToString("N") + "}:account";
        var browser = account + ":browser";
        var code = account + ":proof";
        var ttl = TimeSpan.FromSeconds(10);
        try
        {
            var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.ReserveAsync(account, browser, false, ttl)));
            attempts.Count(n => n != 0).ShouldBe(2);
            await store.PutAsync(code, "test", ttl);
            var reads = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.TakeAsync(code)));
            reads.Count(x => x == "test").ShouldBe(1);
            await store.ResetAsync(account, browser);
            (await store.ReserveAsync(account, null, false, ttl)).ShouldBe(1);
        }
        finally
        {
            await store.ResetAsync(account, browser);
        }
    }
}
