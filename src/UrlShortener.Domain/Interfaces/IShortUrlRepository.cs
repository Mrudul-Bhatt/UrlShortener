using UrlShortener.Domain.Entities;

namespace UrlShortener.Domain.Interfaces;

public interface IShortUrlRepository
{
    Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task InsertAsync(ShortUrl shortUrl, CancellationToken ct = default);
    Task DeactivateAsync(string code, CancellationToken ct = default);
}
