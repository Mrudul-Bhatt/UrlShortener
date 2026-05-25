namespace UrlShortener.Domain.Exceptions;

public sealed class ShortUrlNotFoundException(string code)
    : Exception($"Short URL with code '{code}' was not found.");
