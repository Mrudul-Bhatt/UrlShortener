using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using UrlShortener.Application.DTOs;
using UrlShortener.Application.Services;

namespace UrlShortener.Api.Controllers;

// ---------------------------------------------------------------------------
// UrlController handles the write side of the URL shortener:
//   POST /shorten  — create a new short URL
//   DELETE /{code} — deactivate an existing short URL
//
// [Route("")] sets the base path to the root "/" so our endpoints sit at:
//   /shorten  (not /url/shorten)
//   /{code}   (not /url/{code})
// This matches the clean URL design expected by a shortener service.
//
// Why separate from RedirectController?
//   Redirect (GET /{code}) is the hottest path in the system — it handles
//   1B+ requests/day. Keeping it in its own controller makes it easy to
//   apply different middleware, caching headers, or rate limiting policies
//   per controller without affecting the write path.
// ---------------------------------------------------------------------------
[ApiController]
[Route("")]
public sealed class UrlController(
    UrlShortenerService shortenerService,
    IValidator<ShortenRequest> validator,
    IConfiguration config) : ControllerBase
{
    // -----------------------------------------------------------------------
    // POST /shorten
    // Creates a new short URL from the provided long URL.
    //
    // Why manual validation instead of [ApiController] auto-validation?
    //   [ApiController] triggers ModelState validation before the action runs,
    //   but that only works with DataAnnotations ([Required], [MaxLength] etc).
    //   FluentValidation gives us richer rules (URL format, alias regex,
    //   reserved slug blocklist) with cleaner, testable validator classes.
    //   ValidateAsync() runs the full rule set and we shape the error response
    //   ourselves using ValidationProblemDetails — same RFC 7807 format.
    //
    // Why 201 Created (not 200 OK)?
    //   REST convention: POST that creates a resource returns 201.
    //   The Location header in Created() tells clients exactly where the new
    //   resource lives, which is the short URL path (/{code}).
    // -----------------------------------------------------------------------
    [HttpPost("shorten")]
    [ProducesResponseType(typeof(ShortenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Shorten([FromBody] ShortenRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ValidationProblem(new ValidationProblemDetails(
                validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())));

        // baseUrl is read from config so the returned shortUrl matches whatever
        // domain this service is deployed under (localhost in dev, sho.rt in prod).
        var baseUrl = config["App:BaseUrl"]!.TrimEnd('/');
        var response = await shortenerService.ShortenAsync(request, baseUrl, ct);
        return Created($"/{response.Code}", response);
    }

    // -----------------------------------------------------------------------
    // DELETE /{code}
    // Deactivates a short URL so it no longer redirects.
    //
    // Why soft delete (IsActive = false) instead of hard delete?
    //   Hard deleting a row would leave a gap in analytics history and could
    //   allow the same code to be re-issued to a different URL in the future
    //   (if ID counter is reset). Soft delete preserves audit trail and makes
    //   the "this code existed but was removed" state explicit (410 Gone).
    //
    // Why 204 No Content (not 200 OK)?
    //   REST convention: DELETE that succeeds with no response body returns 204.
    //   There is nothing meaningful to return after a deactivation.
    // -----------------------------------------------------------------------
    [HttpDelete("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromRoute] string code, CancellationToken ct)
    {
        await shortenerService.DeleteAsync(code, ct);
        return NoContent();
    }
}
