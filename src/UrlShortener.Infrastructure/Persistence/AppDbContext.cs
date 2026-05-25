using Microsoft.EntityFrameworkCore;
using UrlShortener.Domain.Entities;

namespace UrlShortener.Infrastructure.Persistence;

// ---------------------------------------------------------------------------
// AppDbContext is the EF Core DbContext for the UrlShortener application.
// It is the single entry point for all database operations in the Infrastructure
// layer and is registered as a scoped service (one instance per HTTP request).
//
// Why ApplyConfigurationsFromAssembly instead of inline fluent API calls?
//   Inline calls (modelBuilder.Entity<ShortUrl>().HasKey(...)) in OnModelCreating
//   grow unmanageable as entity count increases. IEntityTypeConfiguration<T>
//   classes keep each entity's schema definition in its own file and are
//   discovered automatically via reflection — no manual registration needed.
//   See ShortUrlConfiguration for the ShortUrl table schema.
//
// Why no repository methods directly on the context?
//   DbContext is already a unit-of-work and change-tracker. Adding query methods
//   here would duplicate the repository pattern. All data access goes through
//   IShortUrlRepository → ShortUrlRepository, which takes AppDbContext as a
//   constructor parameter.
// ---------------------------------------------------------------------------
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ShortUrl> ShortUrls => Set<ShortUrl>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
