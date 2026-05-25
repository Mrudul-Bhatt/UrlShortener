using StackExchange.Redis;
using UrlShortener.Application.Interfaces;

namespace UrlShortener.Infrastructure.Counter;

public sealed class RedisCounterService(IConnectionMultiplexer redis) : ICounterService
{
    private const string CounterKey = "urlshortener:id_counter";

    // Redis INCR is atomic — at 3,500 writes/sec peak this uses < 0.3% of Redis throughput.
    // For higher scale: Flickr-style range pre-allocation (claim 1,000 IDs per round-trip).
    public async Task<long> GetNextIdAsync(CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        return await db.StringIncrementAsync(CounterKey);
    }
}
