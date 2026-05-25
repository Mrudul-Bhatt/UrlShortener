using Microsoft.AspNetCore.Mvc;
using UrlShortener.Application.Services;

namespace UrlShortener.Api.Controllers;

// ---------------------------------------------------------------------------
// RedirectController handles the single most performance-critical endpoint:
//   GET /{code} — resolve a short code and redirect to the original URL
//
// This is the hottest path in the system. At 1B redirects/day that's
// ~11,600 requests/sec average, peaking at ~35,000/sec. Every millisecond
// here has outsized impact on user experience.
//
// The read path is designed so 99% of requests never reach the database:
//   1. Check Redis cache → HIT (< 1ms) → return 302
//   2. MISS → query PostgreSQL → populate cache → return 302
//
// [Route("")] on both UrlController and RedirectController puts routes at the
// root path. ASP.NET Core's attribute routing differentiates them by HTTP
// method — POST /shorten goes to UrlController, GET /{code} comes here.
// ---------------------------------------------------------------------------
[ApiController]
[Route("")]
public sealed class RedirectController(UrlShortenerService shortenerService) : ControllerBase
{
    // -----------------------------------------------------------------------
    // GET /{code}
    // Looks up the long URL for the given code and issues a redirect.
    //
    // Why 302 Temporary Redirect instead of 301 Permanent?
    //   301 = browser caches the redirect permanently. After the first visit,
    //   the browser goes directly to the destination without ever hitting our
    //   server. This sounds like a win for performance, but it means:
    //     - We cannot track clicks (analytics breaks completely)
    //     - We cannot revoke or change the destination URL
    //     - Expired/deleted URLs still redirect in cached browsers
    //   302 = browser always asks our server, so every click is observable.
    //   bit.ly uses 302 for exactly this reason (analytics + control).
    //   Use 301 only for static, permanent, uncounted links where load
    //   reduction matters more than tracking.
    //
    // Error cases are handled by GlobalExceptionMiddleware, not here:
    //   ShortUrlNotFoundException → 404 Not Found
    //   ShortUrlExpiredException  → 410 Gone
    // This keeps the happy path clean and the error handling centralised.
    // -----------------------------------------------------------------------
    [HttpGet("{code}")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status410Gone)]
    public async Task<IActionResult> Redirect([FromRoute] string code, CancellationToken ct)
    {
        var longUrl = await shortenerService.ResolveAsync(code, ct);
        return new RedirectResult(longUrl, permanent: false);
    }
}
