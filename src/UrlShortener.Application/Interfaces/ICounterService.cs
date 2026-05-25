namespace UrlShortener.Application.Interfaces;

// ---------------------------------------------------------------------------
// ICounterService provides a globally unique, monotonically increasing ID that
// UrlShortenerService uses as the input to Base62Encode when auto-generating
// short codes.
//
// Why a distributed counter instead of a DB SERIAL / IDENTITY column?
//   A DB auto-increment ID is only known after the INSERT completes. That
//   means we would need to: INSERT → read back the generated ID → encode it →
//   UPDATE the row with the code. Two round-trips, and the code can't be
//   pre-computed.
//
//   With a Redis INCR counter we claim a unique ID before the INSERT, encode
//   it immediately, and write the final code in the INSERT in one round-trip.
//   Redis INCR is also atomic by design — no locking, no race conditions,
//   even under thousands of concurrent requests.
//
// Why not UUID?
//   UUIDs are 128-bit random values. Base62-encoding a UUID would produce a
//   ~22-character code — far too long for a URL shortener. Counter-based IDs
//   start at 1 and grow slowly, keeping codes short (1–7 chars for typical
//   traffic volumes).
// ---------------------------------------------------------------------------
public interface ICounterService
{
    // Atomically increments and returns the next ID. Redis INCR guarantees uniqueness.
    Task<long> GetNextIdAsync(CancellationToken ct = default);
}
