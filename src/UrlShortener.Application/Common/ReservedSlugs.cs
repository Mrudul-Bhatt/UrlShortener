namespace UrlShortener.Application.Common;

// ---------------------------------------------------------------------------
// ReservedSlugs lists short codes that must never be issued to users as custom
// aliases, because they collide with real routes or well-known browser paths.
//
// Why a case-insensitive HashSet?
//   Short code lookup is always case-sensitive (codes are opaque tokens), but
//   alias reservation must be case-insensitive: a user requesting "Admin" or
//   "ADMIN" should be blocked just as firmly as "admin". StringComparer
//   .OrdinalIgnoreCase handles this without normalising the input.
//
// What belongs here?
//   - API route prefixes used by this service: "api", "shorten", "health"
//   - Admin/auth paths that could be mistaken for real endpoints
//   - Well-known browser-requested paths that every web server receives
//     regardless of application routes: "favicon.ico", "robots.txt"
//   - Developer tooling paths: "swagger"
//
// Where is this checked?
//   ShortenRequestValidator.cs — validated before any DB or cache write.
// ---------------------------------------------------------------------------
public static class ReservedSlugs
{
    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        "api", "admin", "stats", "health", "login", "register", "shorten",
        "swagger", "favicon.ico", "robots.txt"
    };
}
