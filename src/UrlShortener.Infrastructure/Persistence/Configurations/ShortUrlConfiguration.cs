using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UrlShortener.Domain.Entities;

namespace UrlShortener.Infrastructure.Persistence.Configurations;

// ---------------------------------------------------------------------------
// ShortUrlConfiguration maps the ShortUrl domain entity to the "urls" table
// in PostgreSQL using EF Core's fluent API.
//
// Discovered automatically by AppDbContext.OnModelCreating via
// ApplyConfigurationsFromAssembly — no manual registration required.
//
// Key schema decisions:
//
//   BIGSERIAL identity column for Id
//     PostgreSQL handles auto-increment at the DB level. For alias-based entries
//     the application passes id=0 (a sentinel); the DB ignores it and assigns
//     its own value. UseIdentityByDefaultColumn() enables this "let the DB
//     decide" behaviour while still allowing explicit values when needed.
//
//   Unique index on ShortCode (idx_urls_short_code)
//     Every redirect query is a lookup by short_code, never by id. This index
//     is the single most important performance concern in the schema — without
//     it, every redirect would be a full table scan. The unique constraint also
//     serves as the conflict guard for alias collisions (PostgreSQL error 23505),
//     which ShortUrlRepository translates to AliasConflictException.
//
//   ShortCode max length 20
//     Auto-generated codes are 7 chars (Base62, fixed-length). User aliases are
//     capped at 20 chars by ShortenRequestValidator. 20 is the tighter of the
//     two constraints and prevents unbounded column growth.
//
//   DB-side defaults for CreatedAt and IsActive
//     NOW() and true are set at the DB level as a safety net, but the ShortUrl
//     entity always sets these explicitly in ShortUrl.Create(). The DB defaults
//     exist to keep rows consistent if ever inserted outside of the application.
// ---------------------------------------------------------------------------
public sealed class ShortUrlConfiguration : IEntityTypeConfiguration<ShortUrl>
{
    public void Configure(EntityTypeBuilder<ShortUrl> builder)
    {
        builder.ToTable("urls");
        builder.HasKey(x => x.Id);

        // PostgreSQL BIGSERIAL — auto-increment handled by the DB
        builder.Property(x => x.Id)
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.ShortCode)
            .HasMaxLength(20)
            .IsRequired();

        // The only index that matters: redirect path ALWAYS queries by short_code, never by id
        builder.HasIndex(x => x.ShortCode)
            .IsUnique()
            .HasDatabaseName("idx_urls_short_code");

        builder.Property(x => x.LongUrl)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);

        builder.Property(x => x.ClickCount)
            .HasDefaultValue(0L);
    }
}
