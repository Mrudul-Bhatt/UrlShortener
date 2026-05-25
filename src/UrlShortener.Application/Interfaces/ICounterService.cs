namespace UrlShortener.Application.Interfaces;

public interface ICounterService
{
    // Atomically increments and returns the next ID. Redis INCR guarantees uniqueness.
    Task<long> GetNextIdAsync(CancellationToken ct = default);
}
