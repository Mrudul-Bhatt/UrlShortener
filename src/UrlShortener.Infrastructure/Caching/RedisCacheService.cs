using StackExchange.Redis;
using UrlShortener.Application.Interfaces;

namespace UrlShortener.Infrastructure.Caching;

public sealed class RedisCacheService(IConnectionMultiplexer redis) : ICacheService
{
    private const string KeyPrefix = "urlshortener:url:";

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        var value = await db.StringGetAsync(KeyPrefix + key);
        return value.IsNull ? null : value.ToString();
    }

    public async Task SetAsync(string key, string value, DateTime? expiresAt = null, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();

        // TTL = min(24h, seconds_until_expiry). Cache self-cleans: a HIT means the URL is still live.
        TimeSpan ttl = expiresAt.HasValue
            ? TimeSpan.FromSeconds(Math.Min(86400, Math.Max(1, (expiresAt.Value - DateTime.UtcNow).TotalSeconds)))
            : TimeSpan.FromHours(24);

        await db.StringSetAsync(KeyPrefix + key, value, ttl);
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        await db.KeyDeleteAsync(KeyPrefix + key);
    }
}
