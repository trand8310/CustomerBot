using System;
using System.Threading.Tasks;
using Abp.Runtime.Caching.Redis;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace CustomerBot.Authentication.Captcha;

public interface ILoginCaptchaStore
{
    Task PutAsync(string key, string proof, TimeSpan ttl);
    Task<string> TakeAsync(string key);
    // Reserve the attempt before checking the password, including concurrent requests.
    // 0 = captcha missing, 1 = first attempt, 2 = next attempt requires a captcha.
    Task<int> ReserveAsync(string account, string browser, bool verified, TimeSpan ttl);
    Task ResetAsync(string account, string browser);
}

public sealed class MemoryLoginCaptchaStore : ILoginCaptchaStore, IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 50000 });
    private readonly object _gate = new();

    private void Set(string key, object value, TimeSpan ttl) =>
        _cache.Set(key, value, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = ttl });

    public Task PutAsync(string key, string proof, TimeSpan ttl)
    {
        lock (_gate) Set(key, proof, ttl);
        return Task.CompletedTask;
    }

    public Task<string> TakeAsync(string key)
    {
        lock (_gate)
        {
            var proof = _cache.Get<string>(key);
            _cache.Remove(key);
            return Task.FromResult(proof);
        }
    }

    public Task<int> ReserveAsync(string account, string browser, bool verified, TimeSpan ttl)
    {
        lock (_gate)
        {
            var a = _cache.Get<int>(account);
            var b = browser == null ? 0 : _cache.Get<int>(browser);
            if (!verified && Math.Max(a, b) >= 2) return Task.FromResult(0);
            Set(account, Math.Min(2, a + 1), ttl);
            if (browser != null) Set(browser, Math.Min(2, b + 1), ttl);
            return Task.FromResult(Math.Min(2, Math.Max(a, b) + 1));
        }
    }

    public Task ResetAsync(string account, string browser)
    {
        lock (_gate)
        {
            _cache.Remove(account);
            if (browser != null) _cache.Remove(browser);
        }
        return Task.CompletedTask;
    }

    public void Dispose() => _cache.Dispose();
}

// Use ABP's connection and database. Lua keeps each operation atomic across web instances.
public sealed class RedisLoginCaptchaStore(IAbpRedisCacheDatabaseProvider provider) : ILoginCaptchaStore
{
    private IDatabase Database => provider.GetDatabase();

    public Task PutAsync(string key, string proof, TimeSpan ttl) => Database.StringSetAsync(key, proof, ttl);

    public async Task<string> TakeAsync(string key) =>
        (string)await Database.ScriptEvaluateAsync(
            "local value = redis.call('GET', KEYS[1]); redis.call('DEL', KEYS[1]); return value", [key]);

    public async Task<int> ReserveAsync(string account, string browser, bool verified, TimeSpan ttl) =>
        (int)await Database.ScriptEvaluateAsync("""
            local maximum = 0
            local counts = {}
            for i, key in ipairs(KEYS) do
                counts[i] = tonumber(redis.call('GET', key) or '0')
                maximum = math.max(maximum, counts[i])
            end
            if maximum >= 2 and ARGV[1] == '0' then return 0 end
            for i, key in ipairs(KEYS) do
                redis.call('SET', key, math.min(2, counts[i] + 1), 'EX', ARGV[2])
            end
            return math.min(2, maximum + 1)
            """, Keys(account, browser), [verified ? 1 : 0, (int)ttl.TotalSeconds]);

    public Task ResetAsync(string account, string browser) => Database.KeyDeleteAsync(Keys(account, browser));

    private static RedisKey[] Keys(string account, string browser) =>
        browser == null ? [account] : [account, browser];
}
