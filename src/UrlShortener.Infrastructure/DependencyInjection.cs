using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using UrlShortener.Application.Interfaces;
using UrlShortener.Application.Services;
using UrlShortener.Domain.Interfaces;
using UrlShortener.Infrastructure.Caching;
using UrlShortener.Infrastructure.Counter;
using UrlShortener.Infrastructure.Encoding;
using UrlShortener.Infrastructure.Persistence;
using UrlShortener.Infrastructure.Persistence.Repositories;

namespace UrlShortener.Infrastructure;

// ---------------------------------------------------------------------------
// DependencyInjection exposes a single extension method (AddInfrastructure)
// that registers every Infrastructure-layer service with the DI container.
// Called once from Program.cs at startup.
//
// Why an extension method instead of inline registration in Program.cs?
//   Keeps Program.cs as a thin composition root. All wiring decisions for a
//   layer live in that layer's own assembly, not scattered across the entry
//   point. Adding a new Infrastructure service means editing this file only.
//
// Service lifetime rationale:
//
//   Singleton — IConnectionMultiplexer (Redis)
//     The StackExchange.Redis multiplexer manages a connection pool. It is
//     explicitly thread-safe and designed to be shared. Creating one per
//     request would be extremely expensive (TCP handshake + auth on every call).
//
//   Singleton — ICacheService, ICounterService, IBase62Encoder
//     All three depend solely on IConnectionMultiplexer or immutable config
//     (the Base62 salt). No per-request state, so singleton is safe and avoids
//     repeated allocations.
//
//   Scoped — AppDbContext, IShortUrlRepository, UrlShortenerService
//     EF Core DbContext is not thread-safe and must not be shared across
//     requests. Scoped lifetime gives each request its own instance with its
//     own change tracker, and disposes it at the end of the request.
// ---------------------------------------------------------------------------
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        // PostgreSQL via EF Core
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(config.GetConnectionString("DefaultConnection")));

        // Redis — singleton multiplexer (thread-safe, designed to be shared)
        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(config["Redis:ConnectionString"]!));

        // Adapters
        services.AddScoped<IShortUrlRepository, ShortUrlRepository>();
        services.AddSingleton<ICacheService, RedisCacheService>();
        services.AddSingleton<ICounterService, RedisCounterService>();

        // Base62Encoder is a singleton: the shuffled alphabet is derived once from
        // the salt at startup and reused for every encode/decode call. Fail fast if
        // the salt is missing — without it, all auto-generated codes would use the
        // unshuffled alphabet and be trivially enumerable.
        var salt = config["Base62:Salt"]
            ?? throw new InvalidOperationException("Base62:Salt configuration is required.");
        services.AddSingleton<IBase62Encoder>(_ => new Base62Encoder(salt));

        // Application service
        services.AddScoped<UrlShortenerService>();

        return services;
    }
}
