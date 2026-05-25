namespace UrlShortener.Domain.Entities;

// ---------------------------------------------------------------------------
// ShortUrl is the core aggregate root of the domain.
// It represents one shortened URL and owns all the state and rules that govern
// whether a redirect is valid.
//
// Why private setters?
//   All mutation goes through the static factory (Create) or the explicit
//   behaviour methods (Deactivate, IncrementClickCount). This prevents any
//   code outside this class from putting the entity in an inconsistent state
//   (e.g. setting IsActive=true on an expired record, or setting ClickCount
//   to a negative number).
//
// Why a static Create factory instead of a public constructor?
//   The factory makes the intent explicit ("create a new short URL with these
//   values") and ensures invariants like CreatedAt=UtcNow and IsActive=true
//   are always set at construction. A public constructor would let callers
//   forget those fields or supply arbitrary values.
//
// Properties:
//   Id          — numeric ID sourced from the Redis counter. For alias-based
//                 entries this is 0 (a sentinel; the DB assigns its own SERIAL).
//   ShortCode   — the opaque token used in the redirect URL (e.g. "dnh").
//   LongUrl     — the destination the browser is redirected to.
//   CreatedAt   — UTC timestamp of creation; used for analytics/auditing.
//   ExpiresAt   — optional UTC expiry; null means the URL never expires.
//   IsActive    — soft-delete flag; false means the URL has been deactivated.
//   ClickCount  — total redirect count; incremented on every successful resolve.
// ---------------------------------------------------------------------------
public sealed class ShortUrl
{
    public long Id { get; private set; }
    public string ShortCode { get; private set; } = default!;
    public string LongUrl { get; private set; } = default!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public bool IsActive { get; private set; }
    public long ClickCount { get; private set; }

    // EF Core needs a parameterless constructor to materialise entities from DB rows.
    // Private so no application code can accidentally create an uninitialised instance.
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

    // ---------------------------------------------------------------------------
    // IsExpired
    // Returns true when ExpiresAt is set and that instant is in the past.
    // Callers (UrlShortenerService.ResolveAsync) check this alongside IsActive
    // to decide whether to serve the redirect or throw ShortUrlExpiredException.
    //
    // Why not collapse IsActive and IsExpired into one flag?
    //   They represent two distinct states:
    //     IsExpired → TTL elapsed (automatic, time-driven)
    //     !IsActive → manually deactivated by the owner (explicit intent)
    //   Keeping them separate makes the reason for unavailability auditable.
    // ---------------------------------------------------------------------------
    public bool IsExpired() => ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;

    public void Deactivate() => IsActive = false;

    public void IncrementClickCount() => ClickCount++;
}
