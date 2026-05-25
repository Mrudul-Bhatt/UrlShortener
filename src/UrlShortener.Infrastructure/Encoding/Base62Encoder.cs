using System.Security.Cryptography;
using UrlShortener.Application.Interfaces;
using TextEncoding = System.Text.Encoding;

namespace UrlShortener.Infrastructure.Encoding;

// ---------------------------------------------------------------------------
// Base62Encoder converts a numeric ID (from the Redis counter) into a short
// alphanumeric code suitable for use in a URL path, and back again.
//
// Alphabet shuffling (salt-based obfuscation):
//   A sequential counter produces sequential codes if the standard alphabet
//   order is used (1→"0000001", 2→"0000002", ...). This leaks the total URL
//   count and makes codes trivially enumerable. Shuffling the alphabet with a
//   secret salt makes the mapping non-obvious without adding encryption overhead.
//
//   The shuffle is seeded deterministically from HMACSHA256(salt, fixed-label),
//   so the same salt always produces the same alphabet — all existing codes
//   remain decodable after a service restart.
//
//   CRITICAL: The salt (Base62:Salt in config) must NEVER be rotated after the
//   first URL is created. Changing the salt changes the alphabet, making every
//   existing short code decode to a different (wrong) ID and break all redirects.
//
// Code length (CodeLength = 7):
//   62^7 ≈ 3.5 trillion unique codes. At 1,000 new URLs/sec that's ~111 years
//   of capacity. All codes are left-padded to exactly 7 chars so the URL length
//   is predictable (e.g. "https://sho.rt/a3Bc7xQ").
//
// Registration:
//   Base62Encoder is a singleton — the alphabet is computed once at startup
//   from the salt and reused for every encode/decode call. See DependencyInjection.cs.
// ---------------------------------------------------------------------------
public sealed class Base62Encoder : IBase62Encoder
{
    private const int CodeLength = 7;
    private const string StandardAlphabet = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private readonly char[] _alphabet;
    private readonly Dictionary<char, int> _reverseMap;

    public Base62Encoder(string salt)
    {
        _alphabet = ShuffleAlphabet(salt);
        // Pre-build reverse lookup so Decode is O(n) in code length, not O(n*62).
        _reverseMap = _alphabet
            .Select((c, i) => (c, i))
            .ToDictionary(x => x.c, x => x.i);
    }

    // -----------------------------------------------------------------------
    // Encode
    // Converts a non-negative integer to a fixed-length Base62 string using
    // the shuffled alphabet. Standard base-conversion: repeatedly take id % 62
    // as the least-significant digit (right-to-left), then divide by 62.
    // Remaining positions are padded with _alphabet[0] (the "zero" symbol).
    // -----------------------------------------------------------------------
    public string Encode(long id)
    {
        if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));

        var chars = new char[CodeLength];
        int pos = CodeLength - 1;

        do
        {
            chars[pos--] = _alphabet[id % 62];
            id /= 62;
        } while (id > 0);

        // Pad with the zero symbol
        while (pos >= 0)
            chars[pos--] = _alphabet[0];

        return new string(chars);
    }

    // -----------------------------------------------------------------------
    // Decode
    // Inverse of Encode. Converts a shuffled-alphabet Base62 string back to
    // its numeric ID via the pre-built reverse map. Not used in the hot redirect
    // path — kept for analytics/admin tooling that needs to recover the counter
    // value from a code.
    // -----------------------------------------------------------------------
    public long Decode(string code)
    {
        long result = 0;
        foreach (var c in code)
        {
            result = result * 62 + _reverseMap[c];
        }
        return result;
    }

    // -----------------------------------------------------------------------
    // ShuffleAlphabet
    // Fisher-Yates shuffle seeded from HMACSHA256(salt, fixed-label).
    //
    // Why HMAC instead of using the salt string as a Random seed directly?
    //   Random(string) doesn't exist — we'd have to hash the salt ourselves.
    //   HMACSHA256 gives a well-distributed, cryptographic hash and avoids the
    //   risk of two different salts accidentally producing the same seed value
    //   due to poor hash distribution.
    //
    // Why a fixed label ("base62-shuffle-seed")?
    //   Domain separation: if the same salt is ever reused for a different
    //   HMAC purpose (e.g. signing tokens), the fixed label ensures the outputs
    //   are independent and can't interfere.
    //
    // Same salt → same seed → same shuffle → same alphabet every restart.
    // Salt must NEVER be rotated after the first URL is created.
    // -----------------------------------------------------------------------
    private static char[] ShuffleAlphabet(string salt)
    {
        var chars = StandardAlphabet.ToCharArray();
        using var hmac = new HMACSHA256(TextEncoding.UTF8.GetBytes(salt));
        var hash = hmac.ComputeHash(TextEncoding.UTF8.GetBytes("base62-shuffle-seed"));
        var seed = BitConverter.ToInt32(hash, 0);
        var rng = new Random(seed);

        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return chars;
    }
}
