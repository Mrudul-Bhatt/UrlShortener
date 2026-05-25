using FluentValidation;
using Microsoft.EntityFrameworkCore;
using UrlShortener.Api.Middleware;
using UrlShortener.Application.DTOs;
using UrlShortener.Application.Validators;
using UrlShortener.Infrastructure;
using UrlShortener.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// CONTROLLERS
// We use controller-based routing (not Minimal API) because:
//   - Attribute routing ([HttpGet], [HttpPost]) makes each endpoint's method
//     and path explicit and co-located with the action.
//   - [ApiController] gives us automatic 400 responses, binding source inference,
//     and problem-details formatting out of the box.
//   - Controllers are easier to navigate in an interview setting — the intent
//     of each endpoint is immediately visible from the class structure.
// ---------------------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---------------------------------------------------------------------------
// CORS
// The standalone frontend is opened as a file:// URL in the browser.
// Browsers treat file:// as a "null" origin, which is blocked by default CORS
// policy. AllowAnyOrigin() lets both file:// and any localhost port through.
//
// This is intentionally permissive for a local dev/learning project.
// In production you would restrict this to your actual frontend domain:
//   policy.WithOrigins("https://sho.rt")
// ---------------------------------------------------------------------------
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// ---------------------------------------------------------------------------
// VALIDATION
// FluentValidation is registered per-request (Scoped) because the validator
// itself is stateless, but Scoped matches the lifetime of the HTTP request,
// which is the right boundary for validation logic.
//
// We validate manually in the controller (ValidateAsync) rather than using
// auto-validation middleware. This gives us full control over the response
// shape and avoids magic behavior that's harder to explain in interviews.
// ---------------------------------------------------------------------------
builder.Services.AddScoped<IValidator<ShortenRequest>, ShortenRequestValidator>();

// ---------------------------------------------------------------------------
// INFRASTRUCTURE
// All I/O adapters (PostgreSQL, Redis, Base62 encoder) are registered inside
// AddInfrastructure(), keeping Program.cs free of infrastructure details.
// This is the Composition Root pattern — the only place where we wire
// interfaces to concrete implementations.
// See: src/UrlShortener.Infrastructure/DependencyInjection.cs
// ---------------------------------------------------------------------------
builder.Services.AddInfrastructure(builder.Configuration);

// ---------------------------------------------------------------------------
// HEALTH CHECKS
// Two endpoints are exposed:
//   GET /health/live  — is the process alive? (Kubernetes liveness probe)
//   GET /health/ready — can we serve traffic? checks Postgres + Redis
//
// Separating liveness from readiness matters at scale:
//   - Liveness failure → container is restarted
//   - Readiness failure → container is removed from the load balancer pool
//     but NOT restarted (e.g., during a DB outage, we want pods to go dark,
//     not restart in a crash loop)
// ---------------------------------------------------------------------------
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!, name: "postgres")
    .AddRedis(builder.Configuration["Redis:ConnectionString"]!, name: "redis");

var app = builder.Build();

// ---------------------------------------------------------------------------
// AUTO-MIGRATION (Development only)
// On startup, EF Core checks for any pending migrations and applies them.
// This means you never need to run `dotnet ef database update` manually
// during development — just start the app.
//
// In production, migrations should be applied as a separate deployment step
// (a migration job/init container) before new app pods start, to avoid
// multiple instances running migrations simultaneously.
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

// ---------------------------------------------------------------------------
// MIDDLEWARE PIPELINE ORDER
// ASP.NET Core middleware runs in the order it is registered. Order matters:
//
//   1. UseCors() — must come before any middleware that might short-circuit
//      the pipeline (like auth or routing), so preflight OPTIONS requests
//      always get a CORS response even if auth would reject them.
//
//   2. UseSwagger/UseSwaggerUI — serves the OpenAPI spec and UI. Only needed
//      in dev but left on for convenience. In production, gate this behind
//      an environment check.
//
//   3. GlobalExceptionMiddleware — wraps the rest of the pipeline in a
//      try/catch. Must come AFTER UseCors so CORS headers are already set
//      before we potentially short-circuit with an error response.
//
//   4. MapControllers — the actual routing and action execution.
//
//   5. MapHealthChecks — lightweight, no auth required, always reachable.
// ---------------------------------------------------------------------------
app.UseCors();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<GlobalExceptionMiddleware>();

app.MapControllers();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

await app.RunAsync();

// ---------------------------------------------------------------------------
// Partial class declaration makes Program visible to WebApplicationFactory
// in integration tests. Without this, the test project cannot boot the real
// app in-process (needed for end-to-end controller tests).
// ---------------------------------------------------------------------------
public partial class Program { }
