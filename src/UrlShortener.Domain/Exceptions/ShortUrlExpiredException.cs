namespace UrlShortener.Domain.Exceptions;

public sealed class ShortUrlExpiredException(string code)
    : Exception($"Short URL with code '{code}' has expired or been deactivated.");
