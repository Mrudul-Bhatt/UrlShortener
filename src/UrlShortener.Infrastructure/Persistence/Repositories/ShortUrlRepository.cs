using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrlShortener.Domain.Entities;
using UrlShortener.Domain.Exceptions;
using UrlShortener.Domain.Interfaces;

namespace UrlShortener.Infrastructure.Persistence.Repositories;

public sealed class ShortUrlRepository(AppDbContext db) : IShortUrlRepository
{
    public Task<ShortUrl?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        db.ShortUrls.FirstOrDefaultAsync(x => x.ShortCode == code, ct);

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

    public async Task DeactivateAsync(string code, CancellationToken ct = default)
    {
        var entity = await db.ShortUrls.FirstOrDefaultAsync(x => x.ShortCode == code, ct)
            ?? throw new ShortUrlNotFoundException(code);

        entity.Deactivate();
        await db.SaveChangesAsync(ct);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == "23505";
}
