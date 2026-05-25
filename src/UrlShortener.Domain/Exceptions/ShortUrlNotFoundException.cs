namespace UrlShortener.Domain.Exceptions;

// ---------------------------------------------------------------------------
// ShortUrlNotFoundException is thrown by UrlShortenerService.ResolveAsync when
// the repository returns null for a given short code — meaning no row with
// that code exists in the database at all.
//
// This is distinct from ShortUrlExpiredException, which covers codes that do
// exist but are no longer valid. See ShortUrlExpiredException for the 404 vs
// 410 distinction.
//
// GlobalExceptionMiddleware maps this → HTTP 404 Not Found.
// ---------------------------------------------------------------------------
public sealed class ShortUrlNotFoundException(string code)
    : Exception($"Short URL with code '{code}' was not found.");
