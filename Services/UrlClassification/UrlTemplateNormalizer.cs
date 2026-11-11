using System.Text;
using System.Text.RegularExpressions;

namespace SailNexus.Services.UrlClassification;

/// <summary>
/// .NET port of <c>scraper_service/adaptive/url_template_normalizer.py</c>.
///
/// MUST produce byte-identical templates, hashes, and canonical URLs for
/// the same input. Divergence breaks the pattern learning feedback loop
/// because the Python worker writes outcomes keyed by its hash and the
/// .NET extraction-review flow reads/writes using this implementation's
/// hash. The golden-dataset test (<c>UrlTemplateNormalizerTests</c>)
/// replays the same 50 URLs as the Python test and asserts byte-exact
/// template matches — if either side drifts, the test fails.
///
/// Reasons a reimplementation exists instead of a single source of truth:
///   - The .NET extraction-review flow (ExtractionReviewService.Approve /
///     RejectAsync) needs synchronous access to the template hash, and
///     round-tripping to Python for every review action adds latency and
///     a dependency on the Python service being up.
///   - The Python worker is stateless; it should never block on .NET
///     for URL classification on the crawl hot path.
/// </summary>
public static partial class UrlTemplateNormalizer
{
    // Length of the SHA-256 hex prefix used as the template hash. Mirrors
    // Python's hexdigest()[:32] (16 bytes / 32 hex chars).
    private const int TemplateHashHexLength = 32;

    // Length of the "www." prefix stripped from hosts.
    private const int WwwPrefixLength = 4;

    // Default URL scheme used when input is scheme-less.
    private const string DefaultScheme = "https";

    // Minimum digit count for a trailing-id slug match (e.g. "...-12345").
    private const int MinTrailingIdDigits = 4;

    // Query keys that carry semantic meaning and must NOT be wildcarded.
    // Must match SEMANTIC_QUERY_KEYS in the Python module.
    private static readonly HashSet<string> SemanticQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "type", "category", "make", "model", "condition", "class"
    };

    // Query keys that are tracking noise / cache-busters / session IDs.
    // Must match NOISE_QUERY_KEYS in the Python module.
    private static readonly HashSet<string> NoiseQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "_", "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content",
        "fbclid", "gclid", "msclkid",
        "ref", "referrer",
        "session", "sessionid", "sid",
    };

    // Path-segment classification regexes. ORDER MATCHES THE PYTHON MODULE —
    // specific wins over general. Do not reorder without updating the
    // Python side and the golden dataset test.
    [GeneratedRegex(@"^\d{3,}$")]
    private static partial Regex RePureDigits();

    [GeneratedRegex(
        @"^(?<year>\d{4})-(?<slug>[a-z][a-z0-9]*(?:-[a-z0-9]+)*?)-(?<id>\d{4,})$",
        RegexOptions.IgnoreCase)]
    private static partial Regex ReYearMakeModelId();

    [GeneratedRegex(
        @"^[0-9a-f]{8}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{12}$",
        RegexOptions.IgnoreCase)]
    private static partial Regex ReUuid();

    [GeneratedRegex(@"^[0-9a-f]{16,}$", RegexOptions.IgnoreCase)]
    private static partial Regex ReLongHex();

    [GeneratedRegex(@"^(?<slug>.+?)-(?<id>\d{4,})$")]
    private static partial Regex ReTrailingId();

    /// <summary>
    /// Normalize a URL to its stable template + 32-hex hash + canonical form.
    /// Returns an empty <see cref="NormalizedUrl"/> for empty input so callers
    /// can treat malformed URLs as un-normalizable without try/catch.
    /// </summary>
    public static NormalizedUrl Normalize(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return new NormalizedUrl(string.Empty, string.Empty, string.Empty);
        }

        var trimmed = url.Trim();

        string scheme;
        string host;
        string rawPath;
        string rawQuery;

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            scheme = (uri.Scheme ?? DefaultScheme).ToLowerInvariant();
            host = (uri.Host ?? string.Empty).ToLowerInvariant();
            rawPath = uri.AbsolutePath ?? "/";
            rawQuery = uri.Query.StartsWith('?') ? uri.Query[1..] : uri.Query;
        }
        else
        {
            // Python's urlparse is lenient with malformed input — for
            // "example.com/x" without a scheme, it returns a path with no
            // host. We mirror that behavior so the golden dataset matches.
            scheme = DefaultScheme;
            host = string.Empty;
            rawPath = trimmed;
            rawQuery = string.Empty;
        }

        // Strip www. prefix so www.yachtworld.com and yachtworld.com share
        // a template. Non-www subdomains (e.g. listings.yachtworld.com) are
        // kept — they usually host meaningfully different content.
        if (host.StartsWith("www."))
        {
            host = host[WwwPrefixLength..];
        }

        var templatePath = NormalizePath(rawPath);
        var (templateKeys, keptPairs) = FilterAndSortQueryKeys(rawQuery);

        var template = $"{host}|{templatePath}|[{string.Join(",", templateKeys)}]";
        var templateHash = ComputeTemplateHash(template);

        // Canonical URL: lowercased host, noise params dropped, non-semantic
        // param values wildcarded, fragment always dropped. Path is the
        // ORIGINAL (non-templated) path so the canonical URL still
        // identifies a real resource.
        var canonicalQuery = string.Join("&", keptPairs.Select(p => $"{p.Key}={p.Value}"));
        var canonicalUrl = BuildCanonicalUrl(scheme, host, rawPath, canonicalQuery);

        return new NormalizedUrl(template, templateHash, canonicalUrl);
    }

    /// <summary>
    /// Convenience wrapper returning only the template hash. Mirrors
    /// <c>template_hash_for</c> on the Python side.
    /// </summary>
    public static string TemplateHashFor(string url) => Normalize(url).TemplateHash;

    // ── Internals ───────────────────────────────────────────────────────

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        // Preserve leading / and trailing / so /foo and /foo/ stay distinct.
        // Python's str.split('/') keeps empty strings at the edges; we match.
        var parts = path.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i] = ClassifySegment(parts[i]);
        }
        return string.Join("/", parts);
    }

    private static string ClassifySegment(string segment)
    {
        if (string.IsNullOrEmpty(segment))
        {
            return segment;
        }

        // Pure numeric IDs (>= 3 digits) → {id}
        if (RePureDigits().IsMatch(segment))
        {
            return "{id}";
        }

        // UUIDs (with or without dashes). Checked before year-make-model-id
        // because some UUIDs look like they could match the trailing-id
        // pattern otherwise.
        if (ReUuid().IsMatch(segment))
        {
            return "{uuid}";
        }

        // Long hex strings (commit hashes, row hashes).
        if (ReLongHex().IsMatch(segment))
        {
            return "{uuid}";
        }

        // YachtWorld-style year-make-model-id slugs.
        if (ReYearMakeModelId().IsMatch(segment))
        {
            return "{year-make-model-id}";
        }

        // Slug with a trailing 4+ digit id, e.g. "catalina-30-classic-12345".
        var trailing = ReTrailingId().Match(segment);
        if (trailing.Success && trailing.Groups["id"].Value.Length >= MinTrailingIdDigits)
        {
            return $"{trailing.Groups["slug"].Value}-{{id}}";
        }

        return segment;
    }

    private static (List<string> TemplateKeys, List<(string Key, string Value)> KeptPairs)
        FilterAndSortQueryKeys(string query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return (new List<string>(), new List<(string, string)>());
        }

        var templateKeys = new List<string>();
        var keptPairs = new List<(string Key, string Value)>();

        // Split on '&' and '=' — Python's parse_qsl does the same with
        // keep_blank_values=True.
        foreach (var pair in query.Split('&'))
        {
            if (string.IsNullOrEmpty(pair))
            {
                continue;
            }
            var eq = pair.IndexOf('=');
            string key, value;
            if (eq < 0)
            {
                key = pair;
                value = string.Empty;
            }
            else
            {
                key = pair[..eq];
                value = pair[(eq + 1)..];
            }

            var lowerKey = key.ToLowerInvariant();
            if (NoiseQueryKeys.Contains(lowerKey))
            {
                continue;
            }

            templateKeys.Add(lowerKey);
            if (SemanticQueryKeys.Contains(lowerKey))
            {
                keptPairs.Add((key, value));
            }
            else
            {
                keptPairs.Add((key, "*"));
            }
        }

        // Deduplicate and sort so the template key is stable regardless of
        // query-string ordering in the input.
        var sortedUniqueKeys = templateKeys.Distinct(StringComparer.Ordinal)
                                           .OrderBy(k => k, StringComparer.Ordinal)
                                           .ToList();

        return (sortedUniqueKeys, keptPairs);
    }

    private static string ComputeTemplateHash(string template)
    {
        // Python's hexdigest()[:32] is lowercase hex, first 32 chars (16 bytes).
        return SailNexus.Infrastructure.CryptoUtility.ComputeSha256(template)[..TemplateHashHexLength];
    }

    private static string BuildCanonicalUrl(string scheme, string host, string path, string query)
    {
        // Build manually rather than using UriBuilder — we want exact byte
        // control to match Python's urlunparse output:
        //   "{scheme}://{host}{path}" + (query ? "?{query}" : "")
        //
        // Python's urlunparse emits only "{path}?{query}" when host is empty,
        // so we mirror that for the edge case of scheme-less input.
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(host))
        {
            sb.Append(scheme);
            sb.Append("://");
            sb.Append(host);
        }
        sb.Append(string.IsNullOrEmpty(path) ? "/" : path);
        if (!string.IsNullOrEmpty(query))
        {
            sb.Append('?');
            sb.Append(query);
        }
        return sb.ToString();
    }
}

/// <summary>
/// Result of URL template normalization. Mirrors Python's <c>NormalizedUrl</c>
/// NamedTuple.
/// </summary>
public readonly record struct NormalizedUrl(
    string Template,
    string TemplateHash,
    string CanonicalUrl);
