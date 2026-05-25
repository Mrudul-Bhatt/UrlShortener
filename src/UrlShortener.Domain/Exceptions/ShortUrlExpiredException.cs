namespace UrlShortener.Domain.Exceptions;

// ---------------------------------------------------------------------------
// ShortUrlExpiredException is thrown by UrlShortenerService.ResolveAsync when
// a short code exists in the database but is no longer valid — either its TTL
// has elapsed (IsExpired() == true) or it was manually deactivated (IsActive == false).
//
// Why a distinct exception from ShortUrlNotFoundException?
//   These map to different HTTP semantics:
//     ShortUrlNotFoundException → 404 Not Found  (code never existed)
//     ShortUrlExpiredException  → 410 Gone        (code existed, now unavailable)
//   410 is the correct signal for expired/deleted resources: it tells browsers
//   and search engine crawlers to remove the URL from their indexes permanently.
//   Using 404 for both cases would lose that distinction.
//
// GlobalExceptionMiddleware maps this → HTTP 410 Gone.
// ---------------------------------------------------------------------------
public sealed class ShortUrlExpiredException(string code)
    : Exception($"Short URL with code '{code}' has expired or been deactivated.");
