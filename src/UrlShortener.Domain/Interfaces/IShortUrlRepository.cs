using UrlShortener.Domain.Entities;

namespace UrlShortener.Domain.Interfaces;

// ---------------------------------------------------------------------------
// IShortUrlRepository is the Domain-layer contract for persisting ShortUrl
// aggregates. It lives in the Domain project so that the Application layer can
// depend on it without taking a dependency on Infrastructure (EF Core, Postgres).
//
// Why only three methods?
//   The current use cases require exactly three DB operations:
//     GetByCodeAsync  — resolve a redirect (read path)
//     InsertAsync     — create a new short URL (write path)
//     DeactivateAsync — soft-delete a short URL (delete path)
//   Adding methods speculatively (GetAll, GetByUrl, Count, etc.) would bloat
//   the interface and require stub implementations in every test. Add methods
//   only when a use case actually needs them.
//
// Why return ShortUrl? (not a DTO or projection)
//   The Application layer needs the full entity to check IsActive, IsExpired(),
//   ExpiresAt, and LongUrl in one read. Returning a DTO here would force a
//   second query or a leaky projection concern into the Domain.
//
// Implementation:
//   ShortUrlRepository in Infrastructure.Persistence.Repositories provides
//   the EF Core implementation. Registered via DependencyInjection.cs.
// ---------------------------------------------------------------------------
public interface IShortUrlRepository
{
    // Returns null when no row with that code exists; callers throw ShortUrlNotFoundException.
    Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct = default);

    // Throws AliasConflictException if the ShortCode violates the unique constraint.
    Task InsertAsync(ShortUrl shortUrl, CancellationToken ct = default);

    // Sets IsActive = false. Throws ShortUrlNotFoundException if the code does not exist.
    Task DeactivateAsync(string code, CancellationToken ct = default);
}
