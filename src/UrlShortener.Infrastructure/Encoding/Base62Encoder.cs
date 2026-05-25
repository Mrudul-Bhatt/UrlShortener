using System.Security.Cryptography;
using UrlShortener.Application.Interfaces;
using TextEncoding = System.Text.Encoding;

namespace UrlShortener.Infrastructure.Encoding;

public sealed class Base62Encoder : IBase62Encoder
{
    private const int CodeLength = 7;
    private const string StandardAlphabet = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private readonly char[] _alphabet;
    private readonly Dictionary<char, int> _reverseMap;

    public Base62Encoder(string salt)
    {
        _alphabet = ShuffleAlphabet(salt);
        _reverseMap = _alphabet
            .Select((c, i) => (c, i))
            .ToDictionary(x => x.c, x => x.i);
    }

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

    public long Decode(string code)
    {
        long result = 0;
        foreach (var c in code)
        {
            result = result * 62 + _reverseMap[c];
        }
        return result;
    }

    // Fisher-Yates shuffle seeded from HMACSHA256(salt, fixed-label).
    // Same salt → same alphabet every restart, so all existing codes remain valid.
    // Salt must NEVER be rotated after the first URL is created.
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
