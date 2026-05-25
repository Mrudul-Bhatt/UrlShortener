using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UrlShortener.Domain.Entities;

namespace UrlShortener.Infrastructure.Persistence.Configurations;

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
