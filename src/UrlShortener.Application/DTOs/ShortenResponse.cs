namespace UrlShortener.Application.DTOs;

// ---------------------------------------------------------------------------
// ShortenResponse is the output DTO returned by POST /shorten (201 Created).
//
// Fields:
//   ShortUrl  — the fully-qualified short URL the caller should use and share,
//               e.g. "https://sho.rt/dnh". Built from App:BaseUrl config +
//               the generated/alias code. Clients can use this directly.
//   Code      — just the short code portion ("dnh"), without the host.
//               Useful for clients that construct the URL themselves, or for
//               passing to DELETE /{code} to later deactivate the link.
//   ExpiresAt — UTC datetime when the URL will stop redirecting, or null if
//               the URL has no expiry. Returned so callers can display or
//               store the expiry without a separate lookup.
// ---------------------------------------------------------------------------
public sealed record ShortenResponse(
    string ShortUrl,
    string Code,
    DateTime? ExpiresAt
);
