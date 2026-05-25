using UrlShortener.Application.DTOs;
using UrlShortener.Application.Interfaces;
using UrlShortener.Domain.Entities;
using UrlShortener.Domain.Exceptions;
using UrlShortener.Domain.Interfaces;

namespace UrlShortener.Application.Services;

public sealed class UrlShortenerService(
    IShortUrlRepository repository,
    IBase62Encoder encoder,
    ICacheService cache,
    ICounterService counter)
{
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

    public async Task DeleteAsync(string code, CancellationToken ct = default)
    {
        await repository.DeactivateAsync(code, ct);
        await cache.DeleteAsync(code, ct);
    }
}
