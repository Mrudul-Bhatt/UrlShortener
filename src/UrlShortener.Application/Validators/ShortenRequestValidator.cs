using FluentValidation;
using UrlShortener.Application.Common;
using UrlShortener.Application.DTOs;

namespace UrlShortener.Application.Validators;

// ---------------------------------------------------------------------------
// ShortenRequestValidator enforces business rules on the POST /shorten input
// before any database or cache operations are attempted.
//
// Why FluentValidation instead of DataAnnotations ([Required], [MaxLength])?
//   DataAnnotations are fine for simple presence/length checks, but they
//   cannot express conditional rules ("only validate Alias when it's not null")
//   or cross-field rules cleanly. FluentValidation keeps validation logic in
//   one testable class, separate from the DTO record itself.
//
// Why validate here (Application layer) instead of in the controller?
//   The controller is an HTTP adapter — it should not contain business rules.
//   Placing validation in the Application layer means the rules are enforced
//   regardless of how the service is invoked (HTTP, gRPC, background job, tests).
//
// Validation rules summary:
//   Url      — required, ≤ 2048 chars, must be an absolute http/https URI
//   Alias    — optional; when provided: 1–20 alphanumeric/hyphen/underscore chars,
//              must not match a reserved slug (e.g. "api", "admin", "shorten")
//   TtlDays  — optional; when provided: integer between 1 and 3650 (≈10 years)
// ---------------------------------------------------------------------------
public sealed class ShortenRequestValidator : AbstractValidator<ShortenRequest>
{
    // Pre-compiled regex — validator is registered as a singleton so this is
    // allocated once and reused across all requests.
    private static readonly System.Text.RegularExpressions.Regex AliasRegex =
        new(@"^[a-zA-Z0-9_-]{1,20}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public ShortenRequestValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(BeValidAbsoluteUrl).WithMessage("Url must be a valid absolute HTTP or HTTPS URL.");

        // Alias rules only apply when the caller supplies one (it is optional).
        // When(null) short-circuits so the inner rules never run for auto-generated codes.
        When(x => x.Alias is not null, () =>
        {
            RuleFor(x => x.Alias!)
                .Matches(AliasRegex).WithMessage("Alias must be 1–20 characters: letters, digits, hyphens, underscores.")
                .Must(a => !ReservedSlugs.All.Contains(a)).WithMessage("That alias is reserved.");
        });

        // 3650 days ≈ 10 years — an upper bound to prevent accidental "never expires"
        // entries caused by e.g. passing 999999 instead of omitting the field.
        When(x => x.TtlDays is not null, () =>
        {
            RuleFor(x => x.TtlDays!.Value)
                .InclusiveBetween(1, 3650).WithMessage("TtlDays must be between 1 and 3650.");
        });
    }

    // ---------------------------------------------------------------------------
    // BeValidAbsoluteUrl
    // Rejects relative URLs ("/path"), scheme-less URLs ("example.com"), and
    // non-web schemes ("ftp://", "file://"). Only http and https are safe to
    // redirect a browser to.
    // ---------------------------------------------------------------------------
    private static bool BeValidAbsoluteUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
