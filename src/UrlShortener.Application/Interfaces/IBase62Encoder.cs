namespace UrlShortener.Application.Interfaces;

// ---------------------------------------------------------------------------
// IBase62Encoder converts between a numeric ID and a short alphanumeric code.
//
// Why Base62?
//   Base62 uses digits (0-9), lowercase (a-z), and uppercase (A-Z) — 62 chars.
//   No special characters, so the code is safe to use directly in a URL path
//   without percent-encoding. A 7-char Base62 code covers 62^7 ≈ 3.5 trillion
//   unique values, which is more than sufficient for foreseeable growth.
//
//   Compare to Base64: the extra '+' and '/' characters require URL encoding
//   and make codes less readable. Base62 avoids this entirely.
//
// Encode(id)  — used by UrlShortenerService when generating an auto code.
//               The counter guarantees the input ID is globally unique, so
//               the output code is also guaranteed unique without DB lookups.
//
// Decode(code) — the inverse, useful for analytics or admin tools that need
//               to recover the original counter value from a code. Not used
//               in the hot redirect path.
// ---------------------------------------------------------------------------
public interface IBase62Encoder
{
    string Encode(long id);
    long Decode(string code);
}
