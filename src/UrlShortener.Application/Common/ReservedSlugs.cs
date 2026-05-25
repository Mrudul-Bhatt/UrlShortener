namespace UrlShortener.Application.Common;

public static class ReservedSlugs
{
    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        "api", "admin", "stats", "health", "login", "register", "shorten",
        "swagger", "favicon.ico", "robots.txt"
    };
}
