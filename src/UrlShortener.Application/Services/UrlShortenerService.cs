using UrlShortener.Application.DTOs;
using UrlShortener.Application.Interfaces;
using UrlShortener.Domain.Entities;
using UrlShortener.Domain.Exceptions;
using UrlShortener.Domain.Interfaces;

namespace UrlShortener.Application.Services;

// ---------------------------------------------------------------------------
// UrlShortenerService is the single Application-layer orchestrator.
// It owns three use cases:
//   ShortenAsync  — create a new short URL (alias or auto-generated code)
//   ResolveAsync  — look up a short code and return the original long URL
//   DeleteAsync   — soft-delete a short URL and evict it from cache
//
// Why one service instead of separate command/query handlers (CQRS)?
//   The system has three operations total. A full CQRS setup (command classes,
//   query classes, mediator, handler interfaces) would triple the file count
//   for no real benefit at this scale. A single service class is simpler and
//   just as testable. Adopt CQRS if the operation count grows significantly.
//
// Dependency summary:
//   IShortUrlRepository — persistent store (PostgreSQL via EF Core)
//   IBase62Encoder      — converts a numeric ID to a short alphanumeric code
//   ICacheService       — fast lookup layer (Redis)
//   ICounterService     — atomic distributed counter for unique ID generation
// ---------------------------------------------------------------------------
public sealed class UrlShortenerService(
    IShortUrlRepository repository,
    IBase62Encoder encoder,
    ICacheService cache,
    ICounterService counter)
{
    // -----------------------------------------------------------------------
    // ShortenAsync
    // Creates a new short URL and stores it in both the DB and cache.
    //
    // Two code-generation paths:
    //
    //   Alias provided (user-chosen):
    //     Use the alias string directly. Skip the counter entirely.
    //     If the alias is already taken, InsertAsync will throw
    //     AliasConflictException (unique constraint violation mapped in repo).
    //
    //   No alias (auto-generated):
    //     Get the next atomic ID from the counter service, then Base62-encode
    //     it into a short alphanumeric code (e.g. 12345 → "dnh").
    //     This guarantees globally unique codes without a check-then-insert
    //     race condition because each ID is claimed atomically in Redis.
    //
    // Why write to cache immediately after DB insert?
    //   The first redirect request for a brand-new URL would otherwise always
    //   be a cache miss. Pre-warming the cache here means the very first
    //   visitor gets sub-millisecond lookup, not a DB round-trip.
    // -----------------------------------------------------------------------
    public async Task<ShortenResponse> ShortenAsync(ShortenRequest request, string baseUrl, CancellationToken ct = default)
    {
        DateTime? expiresAt = request.TtlDays.HasValue
            ? DateTime.UtcNow.AddDays(request.TtlDays.Value)
            : null;

        string shortCode;
        long id;

        if (request.Alias is not null)
        {
            shortCode = request.Alias;
            // Aliases don't use the counter; use 0 as a sentinel (ignored by DB — id is auto-generated)
            id = 0;
        }
        else
        {
            id = await counter.GetNextIdAsync(ct);
            shortCode = encoder.Encode(id);
        }

        var shortUrl = ShortUrl.Create(id, shortCode, request.Url, expiresAt);
        await repository.InsertAsync(shortUrl, ct);
        await cache.SetAsync(shortCode, request.Url, expiresAt, ct);

        return new ShortenResponse(
            ShortUrl: $"{baseUrl}/{shortCode}",
            Code: shortCode,
            ExpiresAt: expiresAt
        );
    }

    // -----------------------------------------------------------------------
    // ResolveAsync
    // Returns the long URL for a given short code. This is the hottest path.
    //
    // Cache-first strategy:
    //   1. Check Redis → HIT (< 1ms): return immediately, never touch the DB.
    //   2. MISS: query PostgreSQL, validate the record, populate cache, return.
    //
    // Why throw ShortUrlExpiredException instead of ShortUrlNotFoundException
    // for expired/inactive records?
    //   The GlobalExceptionMiddleware maps these to different HTTP status codes:
    //     ShortUrlNotFoundException → 404 Not Found  (never existed)
    //     ShortUrlExpiredException  → 410 Gone        (existed, now unavailable)
    //   410 is more semantically correct and tells crawlers/browsers to remove
    //   the URL from their indexes, which is the desired behaviour.
    //
    // Cache TTL is aligned to ExpiresAt so Redis auto-evicts expired entries.
    // This means a cache HIT for an expired URL is impossible — Redis will have
    // already dropped it, and the DB path re-checks IsActive / IsExpired as
    // the authoritative source.
    // -----------------------------------------------------------------------
    public async Task<string> ResolveAsync(string code, CancellationToken ct = default)
    {
        // Cache-first: HIT avoids DB entirely (covers ~99% of traffic)
        var cached = await cache.GetAsync(code, ct);
        if (cached is not null)
            return cached;

        var entity = await repository.GetByCodeAsync(code, ct)
            ?? throw new ShortUrlNotFoundException(code);

        if (!entity.IsActive || entity.IsExpired())
            throw new ShortUrlExpiredException(code);

        // Populate cache on miss; TTL aligned to expiry so we never serve a stale redirect
        await cache.SetAsync(code, entity.LongUrl, entity.ExpiresAt, ct);
        return entity.LongUrl;
    }

    // -----------------------------------------------------------------------
    // DeleteAsync
    // Soft-deletes a short URL and removes it from the cache immediately.
    //
    // Why evict from cache on delete?
    //   Without this, a deleted URL could continue redirecting for the
    //   remainder of its Redis TTL (up to hours). Evicting synchronously
    //   makes the deletion take effect within milliseconds everywhere.
    //
    // Order matters: DB first, cache second.
    //   If the cache eviction fails after a successful DB update, the next
    //   cache miss will re-read the DB, find IsActive=false, and throw
    //   ShortUrlExpiredException — the URL will not continue redirecting.
    //   Reversing the order (cache first) risks a brief window where the
    //   URL is evicted from cache but still active in the DB, causing a
    //   spurious DB lookup and re-population of the deleted URL into cache.
    // -----------------------------------------------------------------------
    public async Task DeleteAsync(string code, CancellationToken ct = default)
    {
        await repository.DeactivateAsync(code, ct);
        await cache.DeleteAsync(code, ct);
    }
}
