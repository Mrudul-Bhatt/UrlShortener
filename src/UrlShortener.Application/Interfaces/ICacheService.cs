namespace UrlShortener.Application.Interfaces;

// ---------------------------------------------------------------------------
// ICacheService abstracts the fast lookup layer (Redis in production) from the
// Application layer, so the service logic is not coupled to any specific cache
// technology and can be easily swapped for tests (in-memory) or replaced later.
//
// Contract:
//   GetAsync    — returns the cached long URL for a key, or null on a miss.
//                 Callers treat null as "not in cache; go to DB".
//
//   SetAsync    — stores a key→value pair with an optional absolute expiry.
//                 When expiresAt is null the entry persists until evicted by
//                 Redis memory pressure (LRU). When set, Redis automatically
//                 removes the entry at that instant — no background sweep needed.
//
//   DeleteAsync — explicitly removes an entry on short URL deactivation.
//                 Ensures a deleted URL stops redirecting immediately rather
//                 than waiting for the natural TTL to expire.
//
// Why string keys and values (not typed)?
//   The cache stores only one thing: code → longUrl (both strings).
//   A generic ICacheService<T> would add complexity with no real benefit here.
// ---------------------------------------------------------------------------
public interface ICacheService
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string value, DateTime? expiresAt = null, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
}
