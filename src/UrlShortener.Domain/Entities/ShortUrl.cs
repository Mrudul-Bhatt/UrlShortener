namespace UrlShortener.Domain.Entities;

public sealed class ShortUrl
{
    public long Id { get; private set; }
    public string ShortCode { get; private set; } = default!;
    public string LongUrl { get; private set; } = default!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public bool IsActive { get; private set; }
    public long ClickCount { get; private set; }

    // EF Core needs a parameterless constructor
    private ShortUrl() { }

    public static ShortUrl Create(long id, string shortCode, string longUrl, DateTime? expiresAt = null) =>
        new()
        {
            Id = id,
            ShortCode = shortCode,
            LongUrl = longUrl,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            IsActive = true,
            ClickCount = 0
        };

    public bool IsExpired() => ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;

    public void Deactivate() => IsActive = false;

    public void IncrementClickCount() => ClickCount++;
}
