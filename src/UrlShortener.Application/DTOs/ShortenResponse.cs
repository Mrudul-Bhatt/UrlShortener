namespace UrlShortener.Application.DTOs;

public sealed record ShortenResponse(
    string ShortUrl,
    string Code,
    DateTime? ExpiresAt
);
