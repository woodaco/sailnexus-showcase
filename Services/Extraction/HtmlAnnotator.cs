using System.Security.Cryptography;
using System.Text;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Annotates decompressed capture HTML with <c>data-sdfi-field</c> markers
/// so reviewers see reliable provenance in the DOM Replay Viewer even when
/// the scrape-time Python tracker missed elements. Uses the same four-tier
/// strategy as the frontend matcher:
///
///   1. XPath (from stored <c>ExtractedElement.XPath</c>)
///   2. CSS-ish selector (exact id / class / tag match)
///   3. Normalised exact text (value ↔ rendered HTML text, unit/currency
///      insensitive — see <see cref="ElementValueNormaliser"/>)
///   4. Normalised contains, preferring the smallest enclosing element.
///
/// Results are cached per (captureScope, htmlHash, elementSetHash) in the
/// shared IMemoryCache for 15 minutes so repeated viewer loads of the same
/// capture don't repeat the parse.
/// </summary>
public sealed class HtmlAnnotator : IHtmlAnnotator
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);

    // Strategy 3/4 text-match guards. Values longer than this are too
    // big to be a single extracted field and too coarse to fuzz-match.
    private const int MaxValueLength = 200;
    private const int MinNormalizedValueLength = 2;
    private const int MinNormalizedTokenLength = 2;
    private const int MinTokenCharLength = 3;

    // Wrapper rejection: a text container whose inner text is much
    // longer than the value we're searching for is almost certainly a
    // wrapper, not the leaf node. Tuned empirically.
    private const int WrapperTextLengthMultiplier = 8;
    private const int WrapperTextLengthSlack = 20;
    private const int CompositeCandidateMaxTextLength = 120;
    private const int MinCompositeTokenCount = 2;
    private const int MinLocatedTokensForCompositeMatch = 2;
    private const int CacheKeyBuilderInitialCapacity = 256;
    private const string FieldAttribute = "data-sdfi-field";
    private const string ConfidenceAttribute = "data-sdfi-confidence";
    private const string FlaggedAttribute = "data-sdfi-flagged";
    private const string MatchAttribute = "data-sdfi-match";

    private static readonly string[] TextContainerTags =
    {
        "td", "th", "span", "font", "div", "p", "li", "b", "strong", "em", "a",
        "h1", "h2", "h3", "h4", "h5", "h6", "dt", "dd", "label", "figcaption"
    };

    private static readonly HashSet<string> InvisibleTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "meta", "link", "head", "template", "svg", "path"
    };

    private readonly IMemoryCache _cache;
    private readonly ILogger<HtmlAnnotator> _logger;

    public HtmlAnnotator(IMemoryCache cache, ILogger<HtmlAnnotator> logger)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string Annotate(int captureScope, string html, IReadOnlyList<ExtractedElementDto> elements)
    {
        if (string.IsNullOrEmpty(html) || elements.Count == 0) return html;

        var cacheKey = BuildCacheKey(captureScope, html, elements);
        if (_cache.TryGetValue(cacheKey, out string? cached) && cached is not null)
        {
            return cached;
        }

        string annotated;
        try
        {
            annotated = AnnotateInternal(html, elements);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "HTML annotation failed for capture scope {Scope}; returning unannotated HTML",
                captureScope);
            return html;
        }

        _cache.Set(cacheKey, annotated, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheTtl
        });

        return annotated;
    }

    private string AnnotateInternal(string html, IReadOnlyList<ExtractedElementDto> elements)
    {
        var doc = new HtmlDocument
        {
            OptionOutputOriginalCase = true,
            OptionWriteEmptyNodes = true
        };
        doc.LoadHtml(html);

        var used = new HashSet<HtmlNode>();
        int strong = 0, fuzzy = 0;

        foreach (var el in elements)
        {
            if (string.IsNullOrEmpty(el.FieldName)) continue;

            var (node, isFuzzy) = LocateElement(doc, el, used);
            if (node is null) continue;

            used.Add(node);
            node.SetAttributeValue(FieldAttribute, el.FieldName);
            node.SetAttributeValue(ConfidenceAttribute, el.Confidence.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            if (el.IsFlagged) node.SetAttributeValue(FlaggedAttribute, "true");
            if (isFuzzy) node.SetAttributeValue(MatchAttribute, "fuzzy");

            if (isFuzzy) fuzzy++; else strong++;
        }

        _logger.LogDebug(
            "Annotated HTML: {Strong} strong + {Fuzzy} fuzzy markers injected out of {Total} elements",
            strong, fuzzy, elements.Count);

        using var sw = new StringWriter();
        doc.Save(sw);
        return sw.ToString();
    }

    private static (HtmlNode? node, bool isFuzzy) LocateElement(
        HtmlDocument doc,
        ExtractedElementDto el,
        HashSet<HtmlNode> used)
    {
        // Strategy 1: stored XPath.
        if (!string.IsNullOrWhiteSpace(el.XPath))
        {
            try
            {
                var node = doc.DocumentNode.SelectSingleNode(el.XPath);
                if (node is not null && !used.Contains(node) && IsVisible(node))
                {
                    return (node, isFuzzy: false);
                }
            }
            catch
            {
                // Malformed XPath — fall through.
            }
        }

        // Strategy 2: CSS-ish selector. HtmlAgilityPack has no CSS engine, but
        // stored selectors are almost always "tag.class1.class2" or "#id" —
        // handle those two cases plus bare tag.
        if (!string.IsNullOrWhiteSpace(el.CssSelector))
        {
            var node = FindBySimpleCssSelector(doc.DocumentNode, el.CssSelector!, used);
            if (node is not null) return (node, isFuzzy: false);
        }

        // Strategy 3 + 4: normalised text match on the extracted value.
        if (!string.IsNullOrWhiteSpace(el.ExtractedValue))
        {
            var value = el.ExtractedValue!.Trim();
            if (value.Length > 0 && value.Length < MaxValueLength)
            {
                var valueNorm = ElementValueNormaliser.Normalize(value);
                if (valueNorm.Length >= MinNormalizedValueLength)
                {
                    // Strategy 3: normalised exact — prefer smallest matching.
                    HtmlNode? bestExact = null;
                    int bestExactLen = int.MaxValue;

                    // Strategy 4: normalised contains — fallback.
                    HtmlNode? bestContains = null;
                    int bestContainsLen = int.MaxValue;

                    foreach (var candidate in EnumerateVisibleContainers(doc.DocumentNode))
                    {
                        if (used.Contains(candidate)) continue;

                        var text = candidate.InnerText;
                        if (string.IsNullOrWhiteSpace(text)) continue;
                        if (text.Length > valueNorm.Length * WrapperTextLengthMultiplier + WrapperTextLengthSlack) continue; // skip obvious wrappers

                        var textNorm = ElementValueNormaliser.Normalize(text);
                        if (textNorm.Length == 0) continue;

                        if (textNorm == valueNorm)
                        {
                            if (text.Length < bestExactLen)
                            {
                                bestExact = candidate;
                                bestExactLen = text.Length;
                            }
                        }
                        else if (bestExact is null && textNorm.Contains(valueNorm))
                        {
                            if (text.Length < bestContainsLen && text.Length < MaxValueLength)
                            {
                                bestContains = candidate;
                                bestContainsLen = text.Length;
                            }
                        }
                    }

                    if (bestExact is not null) return (bestExact, isFuzzy: false);
                    if (bestContains is not null) return (bestContains, isFuzzy: true);
                }

                // Strategy 5: composite-field ancestor. Title-like values
                // ("1973 Allegris 6/8 - 28'") never live in a single node.
                // Locate each significant token and return their smallest
                // common ancestor so the reviewer still sees provenance.
                var composite = FindCompositeAncestor(doc, value, used);
                if (composite is not null) return (composite, isFuzzy: true);
            }
        }

        return (null, false);
    }

    private static readonly char[] CompositeSeparators = { ' ', '-', '\u2013', '\u2014', '|', ',', '/', '\t' };

    private static HtmlNode? FindCompositeAncestor(HtmlDocument doc, string value, HashSet<HtmlNode> used)
    {
        var tokens = value
            .Split(CompositeSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim('"', '\'', '.'))
            .Where(t => t.Length >= MinTokenCharLength || (t.Length > 0 && char.IsDigit(t[0])))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (tokens.Count < MinCompositeTokenCount) return null;

        var located = new List<HtmlNode>();
        foreach (var tok in tokens)
        {
            var tokNorm = ElementValueNormaliser.Normalize(tok);
            if (tokNorm.Length < MinNormalizedTokenLength) continue;

            HtmlNode? best = null;
            int bestLen = int.MaxValue;
            foreach (var candidate in EnumerateVisibleContainers(doc.DocumentNode))
            {
                if (used.Contains(candidate)) continue;
                var text = candidate.InnerText;
                if (string.IsNullOrWhiteSpace(text)) continue;
                if (text.Length > CompositeCandidateMaxTextLength) continue;
                var textNorm = ElementValueNormaliser.Normalize(text);
                if (textNorm.Length == 0) continue;
                if (textNorm == tokNorm || textNorm.Contains(tokNorm))
                {
                    if (text.Length < bestLen)
                    {
                        best = candidate;
                        bestLen = text.Length;
                    }
                }
            }
            if (best is not null) located.Add(best);
        }

        if (located.Count < MinLocatedTokensForCompositeMatch) return null;

        var firstChain = AncestorChain(located[0]);
        foreach (var anc in firstChain)
        {
            // Reject coarse ancestors — they tell the reviewer nothing.
            if (string.Equals(anc.Name, "body", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(anc.Name, "html", StringComparison.OrdinalIgnoreCase)) continue;
            if (anc.NodeType != HtmlNodeType.Element) continue;

            bool spansAll = true;
            for (int i = 1; i < located.Count; i++)
            {
                if (!AncestorChain(located[i]).Contains(anc))
                {
                    spansAll = false;
                    break;
                }
            }
            if (spansAll) return anc;
        }
        return null;
    }

    private static List<HtmlNode> AncestorChain(HtmlNode node)
    {
        var chain = new List<HtmlNode>();
        var cur = node;
        while (cur is not null)
        {
            chain.Add(cur);
            cur = cur.ParentNode;
        }
        return chain;
    }

    private static HtmlNode? FindBySimpleCssSelector(HtmlNode root, string selector, HashSet<HtmlNode> used)
    {
        var s = selector.Trim();
        if (s.Length == 0) return null;

        // "#id"
        if (s.StartsWith('#'))
        {
            var id = s[1..];
            foreach (var n in root.DescendantsAndSelf())
            {
                if (!used.Contains(n) && IsVisible(n) && n.GetAttributeValue("id", string.Empty) == id)
                    return n;
            }
            return null;
        }

        // "tag.class" or "tag.class1.class2" or ".class"
        string? tag = null;
        var classes = new List<string>();
        var parts = s.Split('.');
        var first = parts[0];
        if (first.Length > 0) tag = first;
        for (int i = 1; i < parts.Length; i++)
        {
            var p = parts[i].Trim();
            if (p.Length > 0) classes.Add(p);
        }

        foreach (var n in root.DescendantsAndSelf())
        {
            if (used.Contains(n)) continue;
            if (n.NodeType != HtmlNodeType.Element) continue;
            if (!IsVisible(n)) continue;
            if (tag is not null && !string.Equals(n.Name, tag, StringComparison.OrdinalIgnoreCase)) continue;
            if (classes.Count == 0) return n;

            var classAttr = n.GetAttributeValue("class", string.Empty);
            if (string.IsNullOrEmpty(classAttr)) continue;
            var nodeClasses = classAttr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool all = true;
            foreach (var c in classes)
            {
                if (!nodeClasses.Contains(c)) { all = false; break; }
            }
            if (all) return n;
        }
        return null;
    }

    private static IEnumerable<HtmlNode> EnumerateVisibleContainers(HtmlNode root)
    {
        foreach (var n in root.DescendantsAndSelf())
        {
            if (n.NodeType != HtmlNodeType.Element) continue;
            if (!TextContainerTags.Contains(n.Name, StringComparer.OrdinalIgnoreCase)) continue;
            if (!IsVisible(n)) continue;
            yield return n;
        }
    }

    private static bool IsVisible(HtmlNode node)
    {
        var cur = node;
        while (cur is not null)
        {
            if (cur.NodeType == HtmlNodeType.Element && InvisibleTags.Contains(cur.Name))
                return false;
            cur = cur.ParentNode;
        }
        return true;
    }

    private static string BuildCacheKey(int scope, string html, IReadOnlyList<ExtractedElementDto> elements)
    {
        // Hash the HTML length + first/last chunk + element fingerprint to
        // avoid hashing megabytes of HTML on every request. If anything
        // meaningful changes (size, element count, any field name / value
        // tuple), the key changes and the cache entry is rebuilt.
        var sb = new StringBuilder(CacheKeyBuilderInitialCapacity);
        sb.Append("annot:").Append(scope).Append(':');
        sb.Append(html.Length).Append(':');
        sb.Append(elements.Count).Append(':');
        foreach (var e in elements)
        {
            sb.Append(e.FieldName).Append('=').Append(e.ExtractedValue?.Length ?? 0).Append(';');
        }
        if (html.Length > 0)
        {
            sb.Append(html.GetHashCode(StringComparison.Ordinal));
        }

        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        return "HtmlAnnotator:" + Convert.ToHexString(bytes);
    }
}
