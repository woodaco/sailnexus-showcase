using SailNexus.Services.UrlClassification;
using Xunit;

namespace SailNexus.Tests.Unit.Services.UrlClassification;

/// <summary>
/// Golden-dataset parity tests for <see cref="UrlTemplateNormalizer"/>.
///
/// Every URL in this file also appears in
/// <c>scraper_service/tests/test_url_template_normalizer.py::GOLDEN_DATASET</c>
/// with the EXACT same expected template string. If either side drifts,
/// the other test fails too and the divergence gets caught immediately.
///
/// Do NOT update an expectation here without updating the Python side in
/// the same commit.
/// </summary>
public class UrlTemplateNormalizerTests
{
    public static IEnumerable<object[]> GoldenDataset => new[]
    {
        // ── YachtWorld (year-make-model-id) ──
        new object[] {
            "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/",
            "yachtworld.com|/yacht/{year-make-model-id}/|[]"
        },
        new object[] {
            "https://yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123",
            "yachtworld.com|/yacht/{year-make-model-id}|[]"
        },
        new object[] {
            "https://www.yachtworld.com/yacht/1987-catalina-30-54321/",
            "yachtworld.com|/yacht/{year-make-model-id}/|[]"
        },
        new object[] {
            "https://www.yachtworld.com/boats-for-sale/condition-used/",
            "yachtworld.com|/boats-for-sale/condition-used/|[]"
        },
        new object[] {
            "https://www.yachtworld.com/boats/2020/beneteau/oceanis-40/",
            "yachtworld.com|/boats/{id}/beneteau/oceanis-40/|[]"
        },
        new object[] {
            "https://www.yachtworld.com/boats-for-sale/type-sail/page-2/",
            "yachtworld.com|/boats-for-sale/type-sail/page-2/|[]"
        },
        new object[] {
            "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/?utm_source=google&utm_medium=cpc",
            "yachtworld.com|/yacht/{year-make-model-id}/|[]"
        },
        new object[] {
            "https://www.yachtworld.com/boats-for-sale/?type=sail&condition=used&page=3",
            "yachtworld.com|/boats-for-sale/|[condition,page,type]"
        },

        // ── BoatTrader (numeric ID) ──
        new object[] {
            "https://www.boattrader.com/boat/2019-beneteau-oceanis-46-1-8765432/",
            "boattrader.com|/boat/{year-make-model-id}/|[]"
        },
        new object[] {
            "https://www.boattrader.com/boat/8765432/",
            "boattrader.com|/boat/{id}/|[]"
        },
        new object[] {
            "https://www.boattrader.com/boats/type-sail/",
            "boattrader.com|/boats/type-sail/|[]"
        },
        new object[] {
            "https://www.boattrader.com/boats/?length=30-40&price=50000-100000",
            "boattrader.com|/boats/|[length,price]"
        },
        new object[] {
            "https://www.boattrader.com/boat/1234567?ref=homepage",
            "boattrader.com|/boat/{id}|[]"
        },
        new object[] {
            "https://www.boattrader.com/boats/make-catalina/model-30/",
            "boattrader.com|/boats/make-catalina/model-30/|[]"
        },

        // ── SailboatListings (/view/{id}) ──
        new object[] {
            "https://sailboatlistings.com/view/12345",
            "sailboatlistings.com|/view/{id}|[]"
        },
        new object[] {
            "https://sailboatlistings.com/view/987654?type=monohull",
            "sailboatlistings.com|/view/{id}|[type]"
        },
        new object[] {
            "https://sailboatlistings.com/",
            "sailboatlistings.com|/|[]"
        },
        new object[] {
            "https://sailboatlistings.com/search",
            "sailboatlistings.com|/search|[]"
        },
        new object[] {
            "https://sailboatlistings.com/search?make=beneteau&model=oceanis&page=2",
            "sailboatlistings.com|/search|[make,model,page]"
        },
        new object[] {
            "https://sailboatlistings.com/boats/by_type/catamaran",
            "sailboatlistings.com|/boats/by_type/catamaran|[]"
        },

        // ── SailingAnarchy / forum posts ──
        new object[] {
            "https://forums.sailingnetwork.com/thread/123456/reply-7",
            "forums.sailingnetwork.com|/thread/{id}/reply-7|[]"
        },
        new object[] {
            "https://forums.sailingnetwork.com/users/skipper99/",
            "forums.sailingnetwork.com|/users/skipper99/|[]"
        },

        // ── Blog noise ──
        new object[] {
            "https://www.sailmagazine.com/author/jane-doe/",
            "sailmagazine.com|/author/jane-doe/|[]"
        },
        new object[] {
            "https://www.sailmagazine.com/2024/03/15/how-to-trim-a-mainsail/",
            "sailmagazine.com|/{id}/03/15/how-to-trim-a-mainsail/|[]"
        },
        new object[] {
            "https://www.sailmagazine.com/tag/navigation/",
            "sailmagazine.com|/tag/navigation/|[]"
        },
        new object[] {
            "https://www.sailmagazine.com/category/gear/",
            "sailmagazine.com|/category/gear/|[]"
        },
        new object[] {
            "https://blog.example.com/post-title-with-trailing-id-42069/",
            "blog.example.com|/post-title-with-trailing-id-{id}/|[]"
        },
        new object[] {
            "https://blog.example.com/comments/feed/",
            "blog.example.com|/comments/feed/|[]"
        },

        // ── Auth / policy / cart noise ──
        new object[] {
            "https://www.yachtworld.com/account/login",
            "yachtworld.com|/account/login|[]"
        },
        new object[] {
            "https://www.yachtworld.com/account/login?return=/yacht/1234",
            "yachtworld.com|/account/login|[return]"
        },
        new object[] {
            "https://www.boattrader.com/privacy-policy/",
            "boattrader.com|/privacy-policy/|[]"
        },
        new object[] {
            "https://www.boattrader.com/terms-of-service/",
            "boattrader.com|/terms-of-service/|[]"
        },
        new object[] {
            "https://sailboatlistings.com/cart",
            "sailboatlistings.com|/cart|[]"
        },
        new object[] {
            "https://sailboatlistings.com/register",
            "sailboatlistings.com|/register|[]"
        },
        new object[] {
            "https://sailboatlistings.com/forgot-password?token=abc123",
            "sailboatlistings.com|/forgot-password|[token]"
        },

        // ── UUID / long hex slugs ──
        new object[] {
            "https://api.example.com/listings/550e8400-e29b-41d4-a716-446655440000",
            "api.example.com|/listings/{uuid}|[]"
        },
        new object[] {
            "https://api.example.com/listings/550e8400e29b41d4a716446655440000",
            "api.example.com|/listings/{uuid}|[]"
        },
        new object[] {
            "https://snapshots.example.com/fixtures/abcdef0123456789deadbeefcafef00d",
            "snapshots.example.com|/fixtures/{uuid}|[]"
        },

        // ── www. prefix handling ──
        new object[] {
            "https://www.boats.com/view/123",
            "boats.com|/view/{id}|[]"
        },
        new object[] {
            "https://boats.com/view/123",
            "boats.com|/view/{id}|[]"
        },

        // ── Subdomain preservation (non-www) ──
        new object[] {
            "https://listings.yachtworld.com/yacht/1999-hunter-38-55555/",
            "listings.yachtworld.com|/yacht/{year-make-model-id}/|[]"
        },

        // ── Fragments always stripped ──
        new object[] {
            "https://sailboatlistings.com/view/777#specs",
            "sailboatlistings.com|/view/{id}|[]"
        },

        // ── Empty path ──
        new object[] {
            "https://example.com",
            "example.com|/|[]"
        },

        // ── Multiple IDs in path ──
        new object[] {
            "https://www.yachtworld.com/yacht/1990-valiant-47-400123/photos/19",
            "yachtworld.com|/yacht/{year-make-model-id}/photos/19|[]"
        },
        new object[] {
            "https://www.yachtworld.com/yacht/1990-valiant-47-400123/photos/876",
            "yachtworld.com|/yacht/{year-make-model-id}/photos/{id}|[]"
        },

        // ── Noise parameters stripped ──
        new object[] {
            "https://sailboatlistings.com/view/12345?fbclid=xyz&gclid=abc&type=cat",
            "sailboatlistings.com|/view/{id}|[type]"
        },
        new object[] {
            "https://sailboatlistings.com/view/12345?_=1712345678",
            "sailboatlistings.com|/view/{id}|[]"
        },

        // ── Semantic keys preserved in canonical ──
        new object[] {
            "https://www.boattrader.com/boats?category=sailboat&make=beneteau&page=5",
            "boattrader.com|/boats|[category,make,page]"
        },

        // ── Short numeric segments (<3 digits) NOT wildcarded ──
        new object[] {
            "https://example.com/page/12",
            "example.com|/page/12|[]"
        },
        new object[] {
            "https://example.com/page/1",
            "example.com|/page/1|[]"
        },
    };

    [Theory]
    [MemberData(nameof(GoldenDataset))]
    public void Normalize_Template_MatchesPythonGoldenDataset(string url, string expectedTemplate)
    {
        var result = UrlTemplateNormalizer.Normalize(url);
        Assert.True(
            expectedTemplate == result.Template,
            $"Template drift for URL '{url}'. Expected '{expectedTemplate}' but got '{result.Template}'. " +
            "If this is intentional, update the matching entry in scraper_service/tests/test_url_template_normalizer.py::GOLDEN_DATASET in the same commit.");
    }

    [Fact]
    public void GoldenDataset_HasFiftyEntries()
    {
        // Keep in lock-step with the Python side — same size, same URLs.
        var actual = GoldenDataset.Count();
        Assert.True(
            actual == 50,
            $"Golden dataset size drifted from Python side: expected 50 entries, found {actual}. " +
            "Both sides must change together.");
    }

    // ── Hash stability and collision tests ──────────────────────────────

    [Fact]
    public void Hash_IsDeterministic()
    {
        const string url = "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/";
        var first = UrlTemplateNormalizer.Normalize(url).TemplateHash;
        var second = UrlTemplateNormalizer.Normalize(url).TemplateHash;
        Assert.True(
            first == second,
            $"Hash for the same URL changed between calls: '{first}' vs '{second}'. Hashing must be deterministic for cross-run learning to work.");
    }

    [Fact]
    public void Hash_IsThirtyTwoHexChars()
    {
        var hash = UrlTemplateNormalizer.Normalize("https://example.com/").TemplateHash;
        Assert.True(
            hash.Length == 32,
            $"Template hash must be exactly 32 chars (MD5 hex) but was {hash.Length}: '{hash}'.");
        Assert.Matches("^[0-9a-f]{32}$", hash);
    }

    [Fact]
    public void Hash_DistinctTemplatesHaveDistinctHashes()
    {
        var buckets = new Dictionary<string, HashSet<string>>();
        foreach (var row in GoldenDataset)
        {
            var url = (string)row[0];
            var result = UrlTemplateNormalizer.Normalize(url);
            if (!buckets.TryGetValue(result.TemplateHash, out var set))
            {
                set = new HashSet<string>();
                buckets[result.TemplateHash] = set;
            }
            set.Add(result.Template);
        }
        foreach (var (hash, templates) in buckets)
        {
            Assert.True(
                templates.Count == 1,
                $"Hash collision: {hash} maps to {templates.Count} templates: [{string.Join(", ", templates)}]"
            );
        }
    }

    // ── Cross-run learning scenarios (the WHOLE POINT of normalization) ─

    [Fact]
    public void TwoYachtWorldDetailUrls_ShareTemplate()
    {
        var a = UrlTemplateNormalizer.Normalize(
            "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/");
        var b = UrlTemplateNormalizer.Normalize(
            "https://www.yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123/");
        Assert.True(
            a.Template == b.Template,
            $"Two YachtWorld year-make-model-id detail URLs must share a template (the whole point of normalization). Got '{a.Template}' vs '{b.Template}'.");
        Assert.True(
            a.TemplateHash == b.TemplateHash,
            $"Equal templates must hash identically. Templates were '{a.Template}'/'{b.Template}', hashes '{a.TemplateHash}'/'{b.TemplateHash}'.");
    }

    [Fact]
    public void TwoSailboatListingsDetailUrls_ShareTemplate()
    {
        var a = UrlTemplateNormalizer.Normalize("https://sailboatlistings.com/view/12345");
        var b = UrlTemplateNormalizer.Normalize("https://sailboatlistings.com/view/9876543");
        Assert.True(
            a.Template == b.Template,
            $"Two sailboatlistings.com /view/{{id}} URLs must collapse to one template. Got '{a.Template}' vs '{b.Template}'.");
    }

    [Fact]
    public void WwwAndBareHost_ShareTemplate()
    {
        var a = UrlTemplateNormalizer.Normalize("https://www.boats.com/view/123");
        var b = UrlTemplateNormalizer.Normalize("https://boats.com/view/123");
        Assert.True(
            a.Template == b.Template,
            $"www. prefix must be stripped so 'www.boats.com' and 'boats.com' share one template. Got '{a.Template}' vs '{b.Template}'.");
    }

    [Fact]
    public void TrailingSlash_DoesNotCollapse()
    {
        // /foo and /foo/ serve different content on many sites — templates
        // must stay distinct.
        var a = UrlTemplateNormalizer.Normalize(
            "https://example.com/yacht/1979-formosa-51-10000871");
        var b = UrlTemplateNormalizer.Normalize(
            "https://example.com/yacht/1979-formosa-51-10000871/");
        Assert.True(
            a.Template != b.Template,
            $"Trailing slash must NOT be collapsed (different sites serve different content) — both URLs produced template '{a.Template}'.");
    }

    [Fact]
    public void NoiseParams_DoNotAffectTemplate()
    {
        var a = UrlTemplateNormalizer.Normalize(
            "https://sailboatlistings.com/view/123?utm_source=twitter");
        var b = UrlTemplateNormalizer.Normalize(
            "https://sailboatlistings.com/view/456?fbclid=xyz");
        var c = UrlTemplateNormalizer.Normalize("https://sailboatlistings.com/view/789");
        Assert.True(
            a.Template == b.Template,
            $"utm_source and fbclid are noise params; templates should match. Got '{a.Template}' vs '{b.Template}'.");
        Assert.True(
            b.Template == c.Template,
            $"A URL with only noise params must share a template with the bare URL. Got '{b.Template}' vs '{c.Template}'.");
    }

    [Fact]
    public void SemanticParams_Preserved_NoiseParams_Stripped()
    {
        var a = UrlTemplateNormalizer.Normalize(
            "https://sailboatlistings.com/view/123?type=monohull&utm_source=g");
        var b = UrlTemplateNormalizer.Normalize(
            "https://sailboatlistings.com/view/456?type=catamaran&fbclid=x");
        // Both have a semantic 'type' key so they share a template...
        Assert.True(
            a.Template == b.Template,
            $"Both URLs carry the semantic 'type' key, so templates should match. Got '{a.Template}' vs '{b.Template}'.");
        // ...but the canonical URL preserves the real semantic value.
        Assert.Contains("type=monohull", a.CanonicalUrl);
        Assert.Contains("type=catamaran", b.CanonicalUrl);
    }

    [Fact]
    public void QueryKeyOrdering_IsStable()
    {
        var a = UrlTemplateNormalizer.Normalize("https://example.com/x?b=1&a=2&c=3");
        var b = UrlTemplateNormalizer.Normalize("https://example.com/x?c=3&a=2&b=1");
        Assert.True(
            a.Template == b.Template,
            $"Query key ordering must be normalized so reordered URLs share one template. Got '{a.Template}' vs '{b.Template}'.");
    }

    // ── Canonical URL tests ─────────────────────────────────────────────

    [Fact]
    public void CanonicalUrl_StripsFragment()
    {
        var result = UrlTemplateNormalizer.Normalize("https://example.com/path#section-1");
        Assert.DoesNotContain("#", result.CanonicalUrl);
    }

    [Fact]
    public void CanonicalUrl_LowercasesHost()
    {
        var result = UrlTemplateNormalizer.Normalize("https://WWW.YachtWorld.COM/yacht/1234");
        Assert.StartsWith("https://yachtworld.com/", result.CanonicalUrl);
    }

    [Fact]
    public void CanonicalUrl_WildcardsNonSemanticParamValues()
    {
        var result = UrlTemplateNormalizer.Normalize("https://example.com/x?page=5&id=abc");
        Assert.Contains("page=*", result.CanonicalUrl);
        Assert.Contains("id=*", result.CanonicalUrl);
    }

    // ── Edge cases ──────────────────────────────────────────────────────

    [Fact]
    public void EmptyUrl_ReturnsEmptyResult()
    {
        var result = UrlTemplateNormalizer.Normalize(string.Empty);
        Assert.True(
            result.Template == string.Empty,
            $"Empty URL input must yield empty Template, got '{result.Template}'.");
        Assert.True(
            result.TemplateHash == string.Empty,
            $"Empty URL input must yield empty TemplateHash, got '{result.TemplateHash}'.");
        Assert.True(
            result.CanonicalUrl == string.Empty,
            $"Empty URL input must yield empty CanonicalUrl, got '{result.CanonicalUrl}'.");
    }

    [Fact]
    public void Whitespace_Trimmed()
    {
        var a = UrlTemplateNormalizer.Normalize("  https://example.com/x  ");
        var b = UrlTemplateNormalizer.Normalize("https://example.com/x");
        Assert.True(
            a.Template == b.Template,
            $"Leading/trailing whitespace must be trimmed before parsing. Got '{a.Template}' vs '{b.Template}'.");
    }

    [Fact]
    public void TemplateHashFor_Convenience()
    {
        const string url = "https://sailboatlistings.com/view/123";
        var h = UrlTemplateNormalizer.TemplateHashFor(url);
        Assert.True(
            h.Length == 32,
            $"TemplateHashFor must return a 32-char MD5 hex hash, got length {h.Length}: '{h}'.");
        var fullHash = UrlTemplateNormalizer.Normalize(url).TemplateHash;
        Assert.True(
            h == fullHash,
            $"TemplateHashFor convenience must agree with Normalize().TemplateHash. Got '{h}' vs '{fullHash}'.");
    }

    [Fact]
    public void DuplicateQueryKeys_DedupedInTemplate()
    {
        var result = UrlTemplateNormalizer.Normalize(
            "https://example.com/x?tag=a&tag=b&tag=c");
        // The template sees one 'tag' key, not three.
        var tagCount = result.Template.Split("tag").Length - 1;
        Assert.True(
            tagCount == 1,
            $"Duplicate query keys must be deduped in the template (one 'tag' entry expected), but template '{result.Template}' contains {tagCount} occurrences.");
    }

    // ── Segment classification sanity ───────────────────────────────────

    [Fact]
    public void PureDigitSegment_Normalized()
    {
        var result = UrlTemplateNormalizer.Normalize("https://example.com/item/123456");
        Assert.Contains("{id}", result.Template);
    }

    [Fact]
    public void ShortDigitSegment_NotNormalized()
    {
        var result = UrlTemplateNormalizer.Normalize("https://example.com/page/2");
        Assert.DoesNotContain("{id}", result.Template);
        Assert.Contains("/page/2|", result.Template);
    }

    [Fact]
    public void UuidSegment_Normalized()
    {
        var result = UrlTemplateNormalizer.Normalize(
            "https://example.com/x/550e8400-e29b-41d4-a716-446655440000");
        Assert.Contains("{uuid}", result.Template);
    }

    [Fact]
    public void LongHexSegment_Normalized()
    {
        var result = UrlTemplateNormalizer.Normalize(
            "https://example.com/x/deadbeefcafebabe0011223344556677");
        Assert.Contains("{uuid}", result.Template);
    }

    [Fact]
    public void TrailingIdSlugSegment_Normalized()
    {
        var result = UrlTemplateNormalizer.Normalize(
            "https://example.com/boats/catalina-30-classic-12345");
        Assert.Contains("catalina-30-classic-{id}", result.Template);
    }
}
