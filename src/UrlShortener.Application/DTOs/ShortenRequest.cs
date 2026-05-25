namespace UrlShortener.Application.DTOs;

public sealed record ShortenRequest(
    string Url,
    string? Alias = null,
    int? TtlDays = null
);
