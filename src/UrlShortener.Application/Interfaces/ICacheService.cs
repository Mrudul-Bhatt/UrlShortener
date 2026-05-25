namespace UrlShortener.Application.Interfaces;

public interface ICacheService
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string value, DateTime? expiresAt = null, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
}
