using FluentValidation;
using UrlShortener.Application.Common;
using UrlShortener.Application.DTOs;

namespace UrlShortener.Application.Validators;

public sealed class ShortenRequestValidator : AbstractValidator<ShortenRequest>
{
    private static readonly System.Text.RegularExpressions.Regex AliasRegex =
        new(@"^[a-zA-Z0-9_-]{1,20}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public ShortenRequestValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(BeValidAbsoluteUrl).WithMessage("Url must be a valid absolute HTTP or HTTPS URL.");

        When(x => x.Alias is not null, () =>
        {
            RuleFor(x => x.Alias!)
                .Matches(AliasRegex).WithMessage("Alias must be 1–20 characters: letters, digits, hyphens, underscores.")
                .Must(a => !ReservedSlugs.All.Contains(a)).WithMessage("That alias is reserved.");
        });

        When(x => x.TtlDays is not null, () =>
        {
            RuleFor(x => x.TtlDays!.Value)
                .InclusiveBetween(1, 3650).WithMessage("TtlDays must be between 1 and 3650.");
        });
    }

    private static bool BeValidAbsoluteUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
