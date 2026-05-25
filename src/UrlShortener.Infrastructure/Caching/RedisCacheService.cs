using StackExchange.Redis;
using UrlShortener.Application.Interfaces;

namespace UrlShortener.Infrastructure.Caching;

// ---------------------------------------------------------------------------
// RedisCacheService is the ICacheService implementation backed by Redis.
// It stores short-code → long-URL mappings so the redirect path avoids a DB
// round-trip on every request.
//
// Key design decisions:
//
//   Namespaced keys ("urlshortener:url:<code>")
//     Redis is commonly a shared resource across multiple services. Prefixing
//     prevents key collisions and makes it easy to identify or scan our keys
//     with KEYS/SCAN in debugging. The counter key uses a separate prefix
//     ("urlshortener:id_counter") for the same reason.
//
//   IConnectionMultiplexer injected as a singleton
//     StackExchange.Redis multiplexers are expensive to create (TCP handshake,
//     auth). They are explicitly thread-safe and designed to be shared across
//     all requests. GetDatabase() is a cheap, non-allocating call that returns
//     a thin proxy — safe to call per-request.
//
//   CancellationToken accepted but not forwarded to StackExchange.Redis
//     StackExchange.Redis async methods do not accept CancellationTokens —
//     the library manages its own internal timeout (CommandTimeout). The ct
//     parameter is part of the ICacheService contract for future compatibility
//     and is kept to avoid a breaking interface change if a cancellable client
//     is adopted later.
// ---------------------------------------------------------------------------
public sealed class RedisCacheService(IConnectionMultiplexer redis) : ICacheService
{
    private const string KeyPrefix = "urlshortener:url:";

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        var value = await db.StringGetAsync(KeyPrefix + key);
        // RedisValue.IsNull is true when the key doesn't exist or has expired in Redis.
        // Returning null signals a cache miss to the caller (UrlShortenerService.ResolveAsync).
        return value.IsNull ? null : value.ToString();
    }

    public async Task SetAsync(string key, string value, DateTime? expiresAt = null, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();

        // TTL = min(24h, seconds_until_expiry). Cache self-cleans: a HIT means the URL is still live.
        //
        // Why cap at 24 hours?
        //   Without a cap, URLs with no expiry would live in Redis forever and
        //   grow memory unboundedly. 24h is a reasonable working-set window:
        //   popular links stay warm, cold links are evicted and re-fetched from
        //   the DB on next access (rare, so the DB cost is acceptable).
        //
        // Why Math.Max(1, ...)?
        //   Prevents setting a 0-second TTL on a URL expiring within the current
        //   second, which would cause StringSetAsync to store the key with no TTL
        //   (TTL=0 means "no expiry" in Redis). 1 second is close enough to
        //   immediate expiry and Redis will evict it on the next access.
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
