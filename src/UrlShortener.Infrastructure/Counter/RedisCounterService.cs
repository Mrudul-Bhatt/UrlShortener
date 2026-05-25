using StackExchange.Redis;
using UrlShortener.Application.Interfaces;

namespace UrlShortener.Infrastructure.Counter;

// ---------------------------------------------------------------------------
// RedisCounterService is the ICounterService implementation that provides
// globally unique, monotonically increasing IDs for auto-generated short codes.
//
// How it works:
//   Redis INCR atomically increments a string key treated as an integer and
//   returns the new value. Starting from 0, the first call returns 1, the
//   second returns 2, and so on — guaranteed unique with no locking needed.
//
// Why Redis instead of a DB sequence?
//   A DB sequence (PostgreSQL SERIAL / SEQUENCE) requires a round-trip to the
//   database. Using Redis means the ID is claimed before the DB INSERT, letting
//   us compute the Base62 code and write the final row in a single DB call.
//   See ICounterService.cs for the full rationale.
//
// Durability trade-off:
//   By default Redis persistence is async (RDB snapshots). If Redis crashes
//   between snapshots, the counter could restart from a slightly older value
//   and issue duplicate IDs. Mitigation options:
//     1. Enable Redis AOF persistence (appendfsync always) — safest, some latency cost.
//     2. Accept the gap: the DB unique constraint on ShortCode will reject any
//        genuine collision and the service retries with the next counter value.
//   For this project, option 2 is sufficient; the DB is the ultimate arbiter.
//
// Scalability note:
//   Redis INCR is atomic — at 3,500 writes/sec peak this uses < 0.3% of Redis
//   throughput. For higher scale: Flickr-style range pre-allocation (claim 1,000
//   IDs per round-trip, serve locally, only call Redis when the range is exhausted).
// ---------------------------------------------------------------------------
public sealed class RedisCounterService(IConnectionMultiplexer redis) : ICounterService
{
    private const string CounterKey = "urlshortener:id_counter";

    public async Task<long> GetNextIdAsync(CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        return await db.StringIncrementAsync(CounterKey);
    }
}
