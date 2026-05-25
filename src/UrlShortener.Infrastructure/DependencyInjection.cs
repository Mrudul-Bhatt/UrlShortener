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

        // Base62Encoder depends only on the salt — instantiate once
        var salt = config["Base62:Salt"]
            ?? throw new InvalidOperationException("Base62:Salt configuration is required.");
        services.AddSingleton<IBase62Encoder>(_ => new Base62Encoder(salt));

        // Application service
        services.AddScoped<UrlShortenerService>();

        return services;
    }
}
