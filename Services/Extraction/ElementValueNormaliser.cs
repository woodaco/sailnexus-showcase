using System.Net;
using System.Text.RegularExpressions;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Canonicalises display strings for fuzzy comparison so LLM-extracted
/// values (e.g. "174900", "46.17 ft") match rendered HTML text (e.g.
/// "$174,900", "46.17'"). Mirrors the Python <c>normalize_for_match</c>
/// in <c>scraper_service/extraction/element_tracker.py</c> and the
/// frontend <c>normalizeForMatch</c> in <c>highlightManager.ts</c> —
/// all three must stay in sync.
/// </summary>
public static class ElementValueNormaliser
{
    private static readonly Regex StripPunctuationRe =
        new(@"[\s,_$€£¥']+", RegexOptions.Compiled);

    private static readonly Regex UnitSuffixRe =
        new(@"\b(ft|feet|foot|m|meters|metres|hp|kw|kg|lbs?|%)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var decoded = WebUtility.HtmlDecode(raw).ToLowerInvariant();
        decoded = UnitSuffixRe.Replace(decoded, string.Empty);
        decoded = StripPunctuationRe.Replace(decoded, string.Empty);
        return decoded.Trim();
    }
}
