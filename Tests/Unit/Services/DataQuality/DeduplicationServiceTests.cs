using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// Contract + mutation tests for <see cref="DeduplicationService"/>, the class
/// that decides whether the same physical boat scraped from two marketplaces
/// collapses into one listing.
///
/// Everything here is pinned to EXACT values: the canonical source map, the
/// URL-normalisation golden (tracking-param stripping, www strip, param sort),
/// the HIN regex bounds, the listing-id pattern precedence, and every price /
/// year / length similarity band plus the weighted-average arithmetic. Retuning
/// a weight or dropping a tracking param would either flood the catalogue with
/// duplicates or merge two different boats.
/// </summary>
public class DeduplicationServiceTests
{
    private readonly DeduplicationService _sut =
        new(NullLogger<DeduplicationService>.Instance);

    /// <summary>Calls the score function with only the arguments a test cares about.</summary>
    private decimal Score(
        string? hin1 = null, string? hin2 = null,
        string? title1 = null, string? title2 = null,
        decimal? price1 = null, decimal? price2 = null,
        int? year1 = null, int? year2 = null,
        string? make1 = null, string? make2 = null,
        string? model1 = null, string? model2 = null,
        decimal? length1 = null, decimal? length2 = null)
        => _sut.CalculateSimilarityScore(
            hin1, hin2, title1, title2, price1, price2,
            year1, year2, make1, make2, model1, model2, length1, length2);

    #region NormalizeSource

    [Theory]
    [InlineData("  YACHTWORLD.COM ", "YachtWorld")]
    [InlineData("yacht world", "YachtWorld")]
    [InlineData("yacht-world", "YachtWorld")]
    [InlineData("boat trader", "BoatTrader")]
    [InlineData("BoatTrader.com", "BoatTrader")]
    [InlineData("boats.com", "Boats.com")]
    [InlineData("sailboat data", "SailboatData")]
    public void NormalizeSource_KnownVariation_ReturnsCanonicalName(string input, string expected)
    {
        Assert.Equal(expected, _sut.NormalizeSource(input));
    }

    // NOTE: the name deliberately does NOT claim the www-strip is asserted.
    // SourceMappings holds BOTH "yachtworld.com" and "www.yachtworld.com" (and the
    // same for every other site), so deleting the `host.StartsWith(WwwPrefix)` strip
    // in NormalizeSource changes no observable output — it is unreachable-by-effect
    // code. What IS asserted here, and provable by mutation, is that an absolute URL
    // is resolved through its host against the map at all.
    [Fact]
    public void NormalizeSource_AbsoluteUrl_ResolvesHostThroughTheMap()
    {
        Assert.Equal("SailboatListings", _sut.NormalizeSource("https://www.sailboatlistings.com/x?a=1"));
        Assert.Equal("YachtWorld", _sut.NormalizeSource("https://WWW.YachtWorld.com/boats/1"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void NormalizeSource_BlankInput_ReturnsUnknown(string input)
    {
        Assert.Equal("Unknown", _sut.NormalizeSource(input));
    }

    [Fact]
    public void NormalizeSource_UnmappedValue_ReturnsTrimmedInputNotUnknown()
    {
        Assert.Equal("craigslist.org", _sut.NormalizeSource("  craigslist.org  "));
        Assert.Equal("https://unknown-site.example/x", _sut.NormalizeSource("https://unknown-site.example/x"));
    }

    #endregion

    #region NormalizeUrl

    [Fact]
    public void NormalizeUrl_Golden_LowercasesStripsWwwDropsFragmentAndTrackingParamsAndSortsQuery()
    {
        Assert.Equal(
            "https://yachtworld.com/boats/123?a=1&b=2",
            _sut.NormalizeUrl("HTTPS://WWW.YachtWorld.com/boats/123/?utm_source=x&fbclid=y&b=2&a=1#photos"));
    }

    [Theory]
    [InlineData("utm_medium")]
    [InlineData("utm_campaign")]
    [InlineData("utm_term")]
    [InlineData("utm_content")]
    [InlineData("fbclid")]
    [InlineData("gclid")]
    [InlineData("msclkid")]
    [InlineData("dclid")]
    [InlineData("ref")]
    [InlineData("source")]
    [InlineData("medium")]
    [InlineData("campaign")]
    [InlineData("mc_cid")]
    [InlineData("mc_eid")]
    [InlineData("oly_anon_id")]
    [InlineData("oly_enc_id")]
    [InlineData("vero_id")]
    [InlineData("vero_conv")]
    [InlineData("_ga")]
    [InlineData("_gl")]
    [InlineData("affiliate")]
    [InlineData("aff")]
    [InlineData("partner")]
    [InlineData("referrer")]
    [InlineData("UTM_SOURCE")] // case-insensitive set
    public void NormalizeUrl_RemovesEveryTrackingParameter(string param)
    {
        Assert.Equal(
            "https://a.com/x?keep=1",
            _sut.NormalizeUrl($"https://a.com/x?keep=1&{param}=zzz"));
    }

    [Fact]
    public void NormalizeUrl_EmptyPath_BecomesSingleSlash()
    {
        Assert.Equal("https://a.com/", _sut.NormalizeUrl("https://a.com"));
        Assert.Equal("https://a.com/", _sut.NormalizeUrl("https://a.com/"));
    }

    [Fact]
    public void NormalizeUrl_DropsParametersWithEmptyValues()
    {
        Assert.Equal("https://a.com/x?z=1", _sut.NormalizeUrl("https://a.com/x?q=&z=1"));
    }

    [Fact]
    public void NormalizeUrl_TrimsTrailingSlashFromPath()
    {
        Assert.Equal("https://a.com/boats/9", _sut.NormalizeUrl("https://a.com/boats/9/"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeUrl_BlankInput_ReturnsEmptyString(string input)
    {
        Assert.Equal(string.Empty, _sut.NormalizeUrl(input));
    }

    [Fact]
    public void NormalizeUrl_MalformedInput_FallsBackToTrimmedLowercaseWithoutThrowing()
    {
        Assert.Equal("not a url", _sut.NormalizeUrl("  NOT A URL  "));
    }

    public static TheoryData<string> IdempotencyCorpus() => new()
    {
        "HTTPS://WWW.YachtWorld.com/boats/123/?utm_source=x&fbclid=y&b=2&a=1#photos",
        "https://a.com",
        "https://a.com/",
        "https://a.com/x?q=&z=1",
        "https://www.boattrader.com/boat/view/id/9876/",
        "http://SAILBOATLISTINGS.com/listing/42?ref=nl&page=3",
        "https://boats.com/sail/?a=1&A=2",
        "https://a.com/x?z=1&y=2&x=3",
        "https://a.com/deep/path/segment",
        "not a url",
        "https://a.com/x#frag",
        "https://a.com/x?only=value",
    };

    [Theory]
    [MemberData(nameof(IdempotencyCorpus))]
    public void NormalizeUrl_IsIdempotent(string url)
    {
        var once = _sut.NormalizeUrl(url);
        Assert.Equal(once, _sut.NormalizeUrl(once));
    }

    #endregion

    #region NormalizeHIN

    [Fact]
    public void NormalizeHIN_StripsSeparatorsAndUppercases()
    {
        Assert.Equal("ABC1234567890", _sut.NormalizeHIN("abc-1234 5678.90"));
    }

    [Fact]
    public void NormalizeHIN_TooShort_ReturnsNull()
    {
        // 11 alphanumerics — one below the 12-char floor.
        Assert.Null(_sut.NormalizeHIN("ABC12345678"));
    }

    [Fact]
    public void NormalizeHIN_ExactlyMinimumLength_IsAccepted()
    {
        Assert.Equal("ABC123456789", _sut.NormalizeHIN("abc123456789"));
    }

    [Fact]
    public void NormalizeHIN_ExactlyMaximumLength_IsAccepted()
    {
        // 17 characters — the regex upper bound.
        Assert.Equal("ABCDEFGHI12345678", _sut.NormalizeHIN("abcdefghi12345678"));
    }

    [Fact]
    public void NormalizeHIN_AboveMaximumLength_ReturnsNull()
    {
        // 18 characters — one past the regex upper bound.
        Assert.Null(_sut.NormalizeHIN("ABCDEFGHIJ12345678"));
    }

    [Fact]
    public void NormalizeHIN_NonAlphanumericSurvivingTheStrip_ReturnsNull()
    {
        Assert.Null(_sut.NormalizeHIN("ABC-1234-5678-90!"));
        Assert.Null(_sut.NormalizeHIN("ABC/1234/5678/90"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeHIN_BlankInput_ReturnsNull(string? input)
    {
        Assert.Null(_sut.NormalizeHIN(input));
    }

    #endregion

    #region ExtractListingIdFromUrl

    [Theory]
    [InlineData("https://x.com/boats/456", "456")]
    [InlineData("https://x.com/boat/456", "456")]
    [InlineData("https://x.com/listing/789", "789")]
    [InlineData("https://x.com/listings/789", "789")]
    [InlineData("https://x.com/1234567", "1234567")]
    [InlineData("https://x.com/p?id=42", "42")]
    [InlineData("https://x.com/p?a=1&listing_id=99", "99")]
    public void ExtractListingIdFromUrl_KnownPatterns_ReturnsTheId(string url, string expected)
    {
        Assert.Equal(expected, _sut.ExtractListingIdFromUrl(url));
    }

    [Fact]
    public void ExtractListingIdFromUrl_BoatsPatternWinsOverIdQueryParam()
    {
        Assert.Equal("12", _sut.ExtractListingIdFromUrl("https://x.com/boats/12?id=99"));
    }

    [Fact]
    public void ExtractListingIdFromUrl_ListingPatternWinsOverSixDigitPathPattern()
    {
        Assert.Equal("7", _sut.ExtractListingIdFromUrl("https://x.com/listing/7/1234567"));
    }

    [Theory]
    [InlineData("https://x.com/about")]
    [InlineData("https://x.com/12345")] // only 5 digits — below the 6+ rule
    [InlineData("")]
    [InlineData("   ")]
    public void ExtractListingIdFromUrl_NoMatch_ReturnsNull(string url)
    {
        Assert.Null(_sut.ExtractListingIdFromUrl(url));
    }

    #endregion

    #region CalculateSimilarityScore — HIN

    [Fact]
    public void CalculateSimilarityScore_IdenticalHins_ShortCircuitsToOneEvenWhenEverythingElseDiffers()
    {
        var score = _sut.CalculateSimilarityScore(
            "ABC-123456789012", "abc123456789012",
            "a", "zzzz",
            1m, 999999m,
            1901, 2020,
            "Beneteau", "Catalina",
            "Oceanis", "Hunter",
            10m, 900m);

        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void CalculateSimilarityScore_MismatchedHins_AddWeightButNoScore()
    {
        // NOTE: pins the current penalty contract. A valid-but-different HIN pair
        // adds HinWeight (0.25) to the denominator and 0 to the numerator, so an
        // otherwise-perfect year match is diluted from 1.0 to 0.12/0.37.
        var score = Score(
            hin1: "ABC123456789012", hin2: "ZZZ999999999999",
            year1: 2000, year2: 2000);

        Assert.Equal(0.12m / 0.37m, score);
    }

    [Fact]
    public void CalculateSimilarityScore_UnparseableHins_ContributeNothingAtAll()
    {
        // Both HINs fail the regex -> no weight, no short-circuit; only the year signal remains.
        var score = Score(hin1: "SHORT", hin2: "ALSOSHORT", year1: 2000, year2: 2000);

        Assert.Equal(1.0m, score);
    }

    #endregion

    #region CalculateSimilarityScore — year band

    [Theory]
    [InlineData(2000, 2000, 1.0)]
    [InlineData(2000, 2001, 0.8)]
    [InlineData(2001, 2000, 0.8)]
    [InlineData(2000, 2002, 0.5)]
    [InlineData(2000, 2003, 0.2)]
    [InlineData(2000, 1950, 0.2)]
    public void CalculateSimilarityScore_YearOnly_UsesTheYearBands(int y1, int y2, double expected)
    {
        Assert.Equal((decimal)expected, Score(year1: y1, year2: y2));
    }

    [Fact]
    public void CalculateSimilarityScore_YearAtOrBelowMinValidYear_IsExcludedFromScoring()
    {
        // MinValidYear (1900) is exclusive, so 1900 contributes nothing and
        // totalWeight stays 0 -> the divide-by-zero guard returns 0.
        Assert.Equal(0m, Score(year1: 1900, year2: 1900));
        Assert.Equal(0m, Score(year1: 1899, year2: 2000));
        // 1901 is inside the valid range.
        Assert.Equal(1.0m, Score(year1: 1901, year2: 1901));
    }

    #endregion

    #region CalculateSimilarityScore — price band

    [Theory]
    [InlineData(100, 100, 1.0)]
    [InlineData(100, 95, 1.0)]  // 5% — inclusive band-1 boundary
    [InlineData(100, 90, 0.8)]  // 10% — inclusive band-2 boundary
    [InlineData(100, 85, 0.6)]  // 15% — inclusive band-3 boundary
    [InlineData(100, 75, 0.4)]  // 25% — inclusive band-4 boundary
    [InlineData(100, 50, 0.2)]  // beyond band 4 — fallback
    [InlineData(50, 100, 0.2)]  // symmetric: diff is over max(price)
    public void CalculateSimilarityScore_PriceOnly_UsesThePriceBands(int p1, int p2, double expected)
    {
        Assert.Equal((decimal)expected, Score(price1: p1, price2: p2));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(-5, 100)]
    public void CalculateSimilarityScore_NonPositivePrice_IsExcludedFromScoring(int p1, int p2)
    {
        Assert.Equal(0m, Score(price1: p1, price2: p2));
    }

    #endregion

    #region CalculateSimilarityScore — length band

    [Theory]
    [InlineData(100, 98, 1.0)]  // 2% — inclusive band-1 boundary
    [InlineData(100, 95, 0.8)]  // 5% — inclusive band-2 boundary
    [InlineData(100, 90, 0.6)]  // 10% — inclusive band-3 boundary
    [InlineData(100, 80, 0.3)]  // beyond band 3 — fallback
    public void CalculateSimilarityScore_LengthOnly_UsesTheLengthBands(int l1, int l2, double expected)
    {
        Assert.Equal((decimal)expected, Score(length1: l1, length2: l2));
    }

    [Fact]
    public void CalculateSimilarityScore_NonPositiveLength_IsExcludedFromScoring()
    {
        Assert.Equal(0m, Score(length1: 0m, length2: 40m));
    }

    #endregion

    #region CalculateSimilarityScore — weighting and degenerate input

    [Fact]
    public void CalculateSimilarityScore_NoSignalsAtAll_ReturnsZeroWithoutDividingByZero()
    {
        Assert.Equal(0m, _sut.CalculateSimilarityScore(
            null, null, null, null, null, null, null, null, null, null, null, null, null, null));
    }

    [Fact]
    public void CalculateSimilarityScore_OneSidedSignals_AreIgnored()
    {
        Assert.Equal(0m, Score(year1: 2000, year2: null));
        Assert.Equal(0m, Score(price1: 100m, price2: null));
        Assert.Equal(0m, Score(title1: "Beneteau Oceanis", title2: null));
        Assert.Equal(0m, Score(make1: "Beneteau", make2: ""));
    }

    [Fact]
    public void CalculateSimilarityScore_PriceAndYear_AreCombinedAsAWeightedAverage()
    {
        // year exact (1.0 * 0.12) + price 10% band (0.8 * 0.15) over weight 0.27.
        var expected = (1.0m * 0.12m + 0.8m * 0.15m) / 0.27m;

        Assert.Equal(expected, Score(price1: 100m, price2: 90m, year1: 2000, year2: 2000));
    }

    [Fact]
    public void CalculateSimilarityScore_AllNonHinSignalsIdentical_ReturnsOne()
    {
        var score = Score(
            title1: "2005 Beneteau Oceanis 40", title2: "2005 Beneteau Oceanis 40",
            price1: 150000m, price2: 150000m,
            year1: 2005, year2: 2005,
            make1: "Beneteau", make2: "Beneteau",
            model1: "Oceanis 40", model2: "Oceanis 40",
            length1: 40m, length2: 40m);

        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void CalculateSimilarityScore_IsSymmetricInItsArgumentPairs()
    {
        var forward = Score(
            title1: "2005 Beneteau Oceanis 40", title2: "Beneteau Oceanis 400",
            price1: 150000m, price2: 139000m,
            year1: 2005, year2: 2006,
            make1: "Beneteau", make2: "beneteau",
            model1: "Oceanis 40", model2: "Oceanis 400",
            length1: 40m, length2: 39m);

        var reversed = Score(
            title1: "Beneteau Oceanis 400", title2: "2005 Beneteau Oceanis 40",
            price1: 139000m, price2: 150000m,
            year1: 2006, year2: 2005,
            make1: "beneteau", make2: "Beneteau",
            model1: "Oceanis 400", model2: "Oceanis 40",
            length1: 39m, length2: 40m);

        Assert.Equal(forward, reversed);
    }

    [Fact]
    public void CalculateSimilarityScore_IsDeterministic()
    {
        var first = Score(
            title1: "2005 Beneteau Oceanis 40", title2: "Beneteau Oceanis 400",
            price1: 150000m, price2: 139000m,
            year1: 2005, year2: 2006);

        for (var i = 0; i < 25; i++)
        {
            Assert.Equal(first, Score(
                title1: "2005 Beneteau Oceanis 40", title2: "Beneteau Oceanis 400",
                price1: 150000m, price2: 139000m,
                year1: 2005, year2: 2006));
        }
    }

    [Fact]
    public void CalculateSimilarityScore_NeverLeavesTheUnitInterval()
    {
        var seeds = new (decimal P1, decimal P2, int Y1, int Y2, decimal L1, decimal L2)[]
        {
            (1m, 1_000_000m, 1901, 2030, 5m, 500m),
            (100m, 101m, 2000, 2000, 40m, 40.5m),
            (999999m, 1m, 2030, 1901, 500m, 5m),
            (50000m, 47500m, 2010, 2012, 32m, 30m),
        };

        foreach (var s in seeds)
        {
            var score = Score(
                title1: "a boat", title2: "another boat",
                price1: s.P1, price2: s.P2,
                year1: s.Y1, year2: s.Y2,
                make1: "Beneteau", make2: "Catalina",
                model1: "Oceanis", model2: "Oceanis",
                length1: s.L1, length2: s.L2);

            Assert.InRange(score, 0m, 1m);
        }
    }

    #endregion
}
