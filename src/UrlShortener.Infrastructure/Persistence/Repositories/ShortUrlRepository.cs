using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrlShortener.Domain.Entities;
using UrlShortener.Domain.Exceptions;
using UrlShortener.Domain.Interfaces;

namespace UrlShortener.Infrastructure.Persistence.Repositories;

// ---------------------------------------------------------------------------
// ShortUrlRepository is the EF Core implementation of IShortUrlRepository.
// It translates domain operations (get, insert, deactivate) into SQL via
// AppDbContext, and maps infrastructure exceptions to domain exceptions so
// the Application layer never sees EF Core or Npgsql types.
//
// Why translate DbUpdateException → AliasConflictException here?
//   The Application layer depends only on domain types. If the repository
//   let DbUpdateException propagate, the service would need to catch an EF
//   Core type — creating a leaky abstraction and a dependency on Infrastructure
//   from Application. Catching it here keeps the exception boundary clean.
//
// Registered as a scoped service (one instance per HTTP request), matching
// the lifetime of AppDbContext. See DependencyInjection.cs.
// ---------------------------------------------------------------------------
public sealed class ShortUrlRepository(AppDbContext db) : IShortUrlRepository
{
    // FirstOrDefaultAsync returns null when no row matches — the caller
    // (UrlShortenerService.ResolveAsync) throws ShortUrlNotFoundException.
    public Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        db.ShortUrls.FirstOrDefaultAsync(x => x.ShortCode == code, ct);

    // -----------------------------------------------------------------------
    // InsertAsync
    // Adds the entity to the change tracker then flushes to the DB.
    //
    // Why catch DbUpdateException instead of pre-checking for alias uniqueness?
    //   A SELECT-then-INSERT pattern has a TOCTOU race condition: two concurrent
    //   requests could both find the alias free and then both attempt the INSERT.
    //   The unique index on ShortCode is the authoritative enforcement point.
    //   We let the DB reject the duplicate and translate error code 23505
    //   (unique_violation) into a clean domain exception.
    // -----------------------------------------------------------------------
    public async Task InsertAsync(ShortUrl shortUrl, CancellationToken ct = default)
    {
        db.ShortUrls.Add(shortUrl);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // PostgreSQL error 23505 = unique_violation
            throw new AliasConflictException(shortUrl.ShortCode);
        }
    }

    // -----------------------------------------------------------------------
    // DeactivateAsync
    // Loads the entity, calls Deactivate() to set IsActive=false, then saves.
    //
    // Why load the full entity instead of using ExecuteUpdateAsync (bulk update)?
    //   ExecuteUpdateAsync bypasses the EF change tracker and entity methods,
    //   which would skip any future domain logic added to Deactivate() (e.g.
    //   recording a DeactivatedAt timestamp). Loading the entity keeps the
    //   domain model as the authority for what "deactivate" means.
    // -----------------------------------------------------------------------
    public async Task DeactivateAsync(string code, CancellationToken ct = default)
    {
        var entity = await db.ShortUrls.FirstOrDefaultAsync(x => x.ShortCode == code, ct)
            ?? throw new ShortUrlNotFoundException(code);

        entity.Deactivate();
        await db.SaveChangesAsync(ct);
    }

    // SqlState "23505" is the PostgreSQL error code for unique_violation.
    // Checking the inner exception type guards against false positives from
    // other DbUpdateException causes (e.g. FK violations, check constraints).
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == "23505";
}
