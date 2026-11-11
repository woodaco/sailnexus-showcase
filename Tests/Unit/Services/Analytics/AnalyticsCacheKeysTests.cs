using FluentAssertions;
using SailNexus.Services.Analytics;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Analytics;

/// <summary>
/// Key-family shape/stability tests. These guard the invariants the
/// invalidator relies on: every key starts with the root, segment
/// qualifiers for long filters are deterministic, and scope-pattern
/// constants actually cover the keys in their family.
/// </summary>
public class AnalyticsCacheKeysTests
{
    public static IEnumerable<object[]> EveryKey()
    {
        yield return new object[] { AnalyticsCacheKeys.MarketInsights(5, null) };
        yield return new object[] { AnalyticsCacheKeys.MarketStatistics() };
        yield return new object[] { AnalyticsCacheKeys.MarketSentiment(30, null) };
        yield return new object[] { AnalyticsCacheKeys.MarketContextNarrative("seg") };
        yield return new object[] { AnalyticsCacheKeys.MarketDashboard() };
        yield return new object[] { AnalyticsCacheKeys.MarketTrends(30, null, null) };
        yield return new object[] { AnalyticsCacheKeys.MarketSegments(true) };
        yield return new object[] { AnalyticsCacheKeys.InventoryAnalysis(null, null, null, null) };
        yield return new object[] { AnalyticsCacheKeys.SeasonalPatterns(3, null) };
        yield return new object[] { AnalyticsCacheKeys.PricePrediction("abc") };
        yield return new object[] { AnalyticsCacheKeys.PricePredictionForListing(42) };
        yield return new object[] { AnalyticsCacheKeys.UserKpis(7) };
        yield return new object[] { AnalyticsCacheKeys.UserWatchlistMovers(7, 14) };
        yield return new object[] { AnalyticsCacheKeys.UserAnalyticsSummary(7) };
        yield return new object[] { AnalyticsCacheKeys.DailyMetrics(90, null) };
        yield return new object[] { AnalyticsCacheKeys.TopPerformers(5, 30, null) };
        yield return new object[] { AnalyticsCacheKeys.GrowthForecast("12m", null) };
        yield return new object[] { AnalyticsCacheKeys.MarketAlerts(10) };
        yield return new object[] { AnalyticsCacheKeys.AdminOverview() };
        yield return new object[] { AnalyticsCacheKeys.ScraperMetrics() };
        yield return new object[] { AnalyticsCacheKeys.SystemMetrics() };
        yield return new object[] { AnalyticsCacheKeys.QualityAssessment(1) };
        yield return new object[] { AnalyticsCacheKeys.QualityReport(new DateTime(2026, 1, 1), new DateTime(2026, 2, 1), null) };
        yield return new object[] { AnalyticsCacheKeys.QualityTrends(7) };
        yield return new object[] { AnalyticsCacheKeys.Deals(10, null) };
    }

    [Theory]
    [MemberData(nameof(EveryKey))]
    public void EveryKey_StartsWithRootPrefix(string key)
    {
        key.Should().StartWith("analytics:",
            because: "every analytics cache key must be namespaced under the root prefix so the invalidator can scope SCAN/DEL operations, but got '{0}'", key);
    }

    [Fact]
    public void Seg_NullInput_Resolves_All()
    {
        // Null segmentKey -> "all" segment; expect the "all" literal in the key.
        var actual = AnalyticsCacheKeys.MarketInsights(5, null);
        actual.Should().Be("analytics:segment:all:insights:5",
            because: "null segmentKey must canonicalize to the literal 'all' segment, but produced '{0}'", actual);
    }

    [Fact]
    public void Seg_ShortInput_IsPassedThroughVerbatim()
    {
        var actual = AnalyticsCacheKeys.MarketInsights(5, "short");
        actual.Should().Be("analytics:segment:short:insights:5",
            because: "short segment values (<=32 chars) must be passed through verbatim, but produced '{0}'", actual);
    }

    [Fact]
    public void Seg_LongInput_HashesToSixteenHexChars()
    {
        var longSeg = new string('x', 64);
        var key = AnalyticsCacheKeys.MarketInsights(5, longSeg);
        // analytics:segment:<hash>:insights:5 -> hash is third colon-separated token
        var parts = key.Split(':');
        parts.Should().HaveCount(5,
            because: "expected 5 colon-separated segments in '{0}' but split yielded {1} parts", key, parts.Length);
        parts[0].Should().Be("analytics",
            because: "first segment of '{0}' must be the root namespace, got '{1}'", key, parts[0]);
        parts[1].Should().Be("segment",
            because: "second segment of '{0}' must be the 'segment' marker, got '{1}'", key, parts[1]);
        parts[2].Length.Should().Be(16,
            because: "long segment '{0}' (len {1}) should be hashed to a 16-char token, but got '{2}' (len {3}) in key '{4}'",
            longSeg, longSeg.Length, parts[2], parts[2].Length, key);
        parts[2].Should().MatchRegex("^[0-9a-f]{16}$",
            because: "hashed segment token must be lowercase hex; got '{0}' from input of length {1}", parts[2], longSeg.Length);
    }

    [Fact]
    public void Seg_LongInput_Deterministic()
    {
        var longSeg = new string('y', 100);
        var a = AnalyticsCacheKeys.MarketInsights(5, longSeg);
        var b = AnalyticsCacheKeys.MarketInsights(5, longSeg);
        a.Should().Be(b,
            because: "segment hashing must be deterministic for cache hits; got '{0}' vs '{1}' from identical input of length {2}",
            a, b, longSeg.Length);
    }

    [Fact]
    public void Seg_BoundaryAt32Chars_IsVerbatim()
    {
        var seg32 = new string('a', 32);
        var expected = $"analytics:segment:{seg32}:insights:5";
        var actual = AnalyticsCacheKeys.MarketInsights(5, seg32);
        actual.Should().Be(expected,
            because: "32-char segment is at the verbatim/hash boundary and must be passed through; expected '{0}' got '{1}'", expected, actual);
    }

    [Fact]
    public void UserScopePattern_IsPrefixOfUserKeys()
    {
        var pattern = AnalyticsCacheKeys.UserScopePattern(7).TrimEnd('*');
        var kpis = AnalyticsCacheKeys.UserKpis(7);
        var movers = AnalyticsCacheKeys.UserWatchlistMovers(7, 14);
        var summary = AnalyticsCacheKeys.UserAnalyticsSummary(7);
        kpis.Should().StartWith(pattern,
            because: "UserScopePattern '{0}' must cover UserKpis key '{1}'", pattern, kpis);
        movers.Should().StartWith(pattern,
            because: "UserScopePattern '{0}' must cover UserWatchlistMovers key '{1}'", pattern, movers);
        summary.Should().StartWith(pattern,
            because: "UserScopePattern '{0}' must cover UserAnalyticsSummary key '{1}'", pattern, summary);
    }

    [Fact]
    public void ListingScopePattern_IsPrefixOfListingKeys()
    {
        var pattern = AnalyticsCacheKeys.ListingScopePattern(99).TrimEnd('*');
        var pred = AnalyticsCacheKeys.PricePredictionForListing(99);
        var qa = AnalyticsCacheKeys.QualityAssessment(99);
        pred.Should().StartWith(pattern,
            because: "ListingScopePattern '{0}' must cover PricePredictionForListing key '{1}'", pattern, pred);
        qa.Should().StartWith(pattern,
            because: "ListingScopePattern '{0}' must cover QualityAssessment key '{1}'", pattern, qa);
    }

    [Fact]
    public void MarketScopePattern_IsPrefixOfMarketKeys()
    {
        var pattern = AnalyticsCacheKeys.MarketScopePattern().TrimEnd('*');
        var stats = AnalyticsCacheKeys.MarketStatistics();
        var dash = AnalyticsCacheKeys.MarketDashboard();
        var trends = AnalyticsCacheKeys.MarketTrends(30, null, null);
        stats.Should().StartWith(pattern,
            because: "MarketScopePattern '{0}' must cover MarketStatistics key '{1}'", pattern, stats);
        dash.Should().StartWith(pattern,
            because: "MarketScopePattern '{0}' must cover MarketDashboard key '{1}'", pattern, dash);
        trends.Should().StartWith(pattern,
            because: "MarketScopePattern '{0}' must cover MarketTrends key '{1}'", pattern, trends);
    }

    [Fact]
    public void AdminScopePattern_IsPrefixOfAdminKeys()
    {
        var pattern = AnalyticsCacheKeys.AdminScopePattern().TrimEnd('*');
        var overview = AnalyticsCacheKeys.AdminOverview();
        var scraper = AnalyticsCacheKeys.ScraperMetrics();
        var system = AnalyticsCacheKeys.SystemMetrics();
        overview.Should().StartWith(pattern,
            because: "AdminScopePattern '{0}' must cover AdminOverview key '{1}'", pattern, overview);
        scraper.Should().StartWith(pattern,
            because: "AdminScopePattern '{0}' must cover ScraperMetrics key '{1}'", pattern, scraper);
        system.Should().StartWith(pattern,
            because: "AdminScopePattern '{0}' must cover SystemMetrics key '{1}'", pattern, system);
    }

    [Fact]
    public void QualityScopePattern_IsPrefixOfQualityKeys()
    {
        var pattern = AnalyticsCacheKeys.QualityScopePattern().TrimEnd('*');
        var report = AnalyticsCacheKeys.QualityReport(new DateTime(2026, 1, 1), new DateTime(2026, 2, 1), null);
        var trends = AnalyticsCacheKeys.QualityTrends(7);
        report.Should().StartWith(pattern,
            because: "QualityScopePattern '{0}' must cover QualityReport key '{1}'", pattern, report);
        trends.Should().StartWith(pattern,
            because: "QualityScopePattern '{0}' must cover QualityTrends key '{1}'", pattern, trends);
    }

    [Fact]
    public void SegmentScopePattern_IsPrefixOfSegmentKeys()
    {
        var pattern = AnalyticsCacheKeys.SegmentScopePattern("all").TrimEnd('*');
        var insights = AnalyticsCacheKeys.MarketInsights(5, null);
        var daily = AnalyticsCacheKeys.DailyMetrics(90, null);
        var top = AnalyticsCacheKeys.TopPerformers(5, 30, null);
        var growth = AnalyticsCacheKeys.GrowthForecast("12m", null);
        var deals = AnalyticsCacheKeys.Deals(10, null);
        insights.Should().StartWith(pattern,
            because: "SegmentScopePattern('all') '{0}' must cover MarketInsights key '{1}'", pattern, insights);
        daily.Should().StartWith(pattern,
            because: "SegmentScopePattern('all') '{0}' must cover DailyMetrics key '{1}'", pattern, daily);
        top.Should().StartWith(pattern,
            because: "SegmentScopePattern('all') '{0}' must cover TopPerformers key '{1}'", pattern, top);
        growth.Should().StartWith(pattern,
            because: "SegmentScopePattern('all') '{0}' must cover GrowthForecast key '{1}'", pattern, growth);
        deals.Should().StartWith(pattern,
            because: "SegmentScopePattern('all') '{0}' must cover Deals key '{1}'", pattern, deals);
    }
}
