namespace UrlShortener.Application.DTOs;

// ---------------------------------------------------------------------------
// ShortenRequest is the input DTO for the POST /shorten endpoint.
//
// Fields:
//   Url      — the long URL to shorten. Required; must be an absolute http/https URI.
//   Alias    — optional user-chosen short code (e.g. "my-link").
//              When null, a code is auto-generated via Base62(counter).
//              When provided, it must pass ShortenRequestValidator alias rules
//              and must not match a reserved slug.
//   TtlDays  — optional lifetime in days. When null the URL never expires.
//              When set, ExpiresAt is computed as UtcNow + TtlDays and stored
//              in the DB; Redis TTL is aligned to the same instant so expired
//              entries are evicted automatically.
//
// Why a record instead of a class?
//   Records give value-equality semantics, which makes unit tests cleaner
//   (no need to override Equals). Immutability also prevents accidental
//   mutation of request data inside the service or validator.
// ---------------------------------------------------------------------------
public sealed record ShortenRequest(
    string Url,
    string? Alias = null,
    int? TtlDays = null
);
