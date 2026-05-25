using Microsoft.AspNetCore.Mvc;
using UrlShortener.Domain.Exceptions;

namespace UrlShortener.Api.Middleware;

// ---------------------------------------------------------------------------
// GlobalExceptionMiddleware
// A single catch-all exception handler that sits around the entire pipeline.
//
// Why centralised exception handling instead of try/catch in each controller?
//   Controllers should only contain happy-path logic. If every controller
//   catches its own exceptions, you get duplicated error-shaping code and
//   inconsistent response formats. A single middleware guarantees that every
//   unhandled exception produces the same RFC 7807 Problem Details response,
//   regardless of which controller or service threw it.
//
// Why not use app.UseExceptionHandler() built into ASP.NET Core?
//   UseExceptionHandler() is a valid alternative, but it re-executes a
//   separate endpoint internally, which adds a pipeline round-trip and makes
//   the flow harder to follow. A simple try/catch middleware is explicit,
//   easy to test, and straightforward to explain.
//
// RFC 7807 Problem Details format:
//   { "status": 404, "title": "Not Found", "detail": "..." }
//   This is the standard JSON error format for HTTP APIs. All our error
//   responses use this shape so clients can handle errors uniformly.
// ---------------------------------------------------------------------------
public sealed class GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            // Pass the request to the next middleware/controller in the pipeline
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        // ---------------------------------------------------------------------------
        // Map domain exceptions → HTTP status codes.
        //
        // Domain exceptions are thrown by the Application layer when business rules
        // are violated. They carry semantic meaning that maps directly to HTTP:
        //
        //   ShortUrlNotFoundException → 404 Not Found
        //     The code doesn't exist in the database at all.
        //
        //   ShortUrlExpiredException  → 410 Gone
        //     410 is more specific than 404. It tells the client "this resource
        //     existed but has been permanently removed". Browsers and crawlers treat
        //     410 as a signal to remove the URL from indexes, which is correct
        //     behaviour for an expired or deleted short URL.
        //
        //   AliasConflictException    → 409 Conflict
        //     The requested alias is already taken by another URL. The client
        //     should retry with a different alias (or omit it to get an auto-
        //     generated code).
        //
        //   Anything else             → 500 Internal Server Error
        //     Unexpected exceptions. We log these at Error level because they
        //     represent bugs or infrastructure failures that need investigation.
        //     We deliberately do NOT include the raw exception message in the
        //     response to avoid leaking internal implementation details to clients.
        // ---------------------------------------------------------------------------
        var (status, title, detail) = ex switch
        {
            ShortUrlNotFoundException e => (StatusCodes.Status404NotFound,    "Not Found", e.Message),
            ShortUrlExpiredException e  => (StatusCodes.Status410Gone,        "Gone",      e.Message),
            AliasConflictException e    => (StatusCodes.Status409Conflict,    "Conflict",  e.Message),
            _                          => (StatusCodes.Status500InternalServerError, "Internal Server Error", "An unexpected error occurred.")
        };

        // Only log 500s — domain exceptions (404, 409, 410) are expected business
        // outcomes, not errors. Logging them would create alert noise and make it
        // harder to spot real infrastructure failures in a production log stream.
        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(ex, "Unhandled exception");

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = status,
            Title  = title,
            Detail = detail
        };

        await context.Response.WriteAsJsonAsync(problem);
    }
}
