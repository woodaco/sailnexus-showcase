using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Services.Analytics;

/// <summary>
/// Canonical key generators for the analytics cache. Every analytics call site
/// that writes to <see cref="SailNexus.Infrastructure.ICacheService"/> must use a
/// key from here so <see cref="IAnalyticsCacheInvalidator"/> can find and evict it.
/// </summary>
/// <remarks>
/// <para>
/// Prefix convention: "analytics:&lt;scope&gt;:&lt;concern&gt;:&lt;qualifier&gt;". Scopes are
/// <c>user</c>, <c>listing</c>, <c>segment</c>, <c>market</c>, <c>admin</c>, <c>quality</c>.
/// Scoping lets the invalidator evict by pattern when one of those entities changes.
/// </para>
/// <para>
/// Segment qualifier: when a filter is present we hash it to keep keys short and bounded.
/// </para>
/// </remarks>
public static class AnalyticsCacheKeys
{
    public const string Root = "analytics";

    // ----- Market / segment-scoped -----
    public static string MarketInsights(int limit, string? segmentKey)
        => $"{Root}:segment:{Seg(segmentKey)}:insights:{limit}";

    public static string MarketStatistics()
        => $"{Root}:market:statistics";

    public static string MarketSentiment(int days, string? category)
        => $"{Root}:market:sentiment:{days}:{category ?? "all"}";

    public static string MarketContextNarrative(string segmentKey)
        => $"{Root}:segment:{segmentKey}:narrative";

    public static string MarketDashboard()
        => $"{Root}:market:dashboard";

    public static string MarketTrends(int days, string? segment, string? location)
        => $"{Root}:market:trends:{days}:{segment ?? "all"}:{location ?? "all"}";

    public static string MarketSegments(bool includeMetrics)
        => $"{Root}:market:segments:{includeMetrics}";

    public static string InventoryAnalysis(string? location, string? manufacturer, int? minYear, int? maxYear)
        => $"{Root}:market:inventory:{location ?? "all"}:{manufacturer ?? "all"}:{minYear?.ToString() ?? "*"}:{maxYear?.ToString() ?? "*"}";

    public static string SeasonalPatterns(int years, string? category)
        => $"{Root}:market:seasonal:{years}:{category ?? "all"}";

    // ----- Price prediction (listing-scoped when boatId known) -----
    public static string PricePrediction(string featureHash)
        => $"{Root}:prediction:price:{featureHash}";

    public static string PricePredictionForListing(int listingId)
        => $"{Root}:listing:{listingId}:prediction:price";

    // ----- User-scoped -----
    public static string UserKpis(int userId)
        => $"{Root}:user:{userId}:kpis";

    public static string UserWatchlistMovers(int userId, int days)
        => $"{Root}:user:{userId}:watchlist-movers:{days}";

    public static string UserAnalyticsSummary(int userId)
        => $"{Root}:user:{userId}:summary";

    // ----- Daily metrics / forecast -----
    public static string DailyMetrics(int days, string? segmentKey)
        => $"{Root}:segment:{Seg(segmentKey)}:daily:{days}";

    public static string TopPerformers(int limit, int daysBack, string? segmentKey)
        => $"{Root}:segment:{Seg(segmentKey)}:performers:{limit}:{daysBack}";

    public static string GrowthForecast(string timeframe, string? segmentKey)
        => $"{Root}:segment:{Seg(segmentKey)}:forecast:{timeframe}";

    public static string MarketAlerts(int limit)
        => $"{Root}:market:alerts:{limit}";

    // ----- Admin -----
    public static string AdminOverview()
        => $"{Root}:admin:overview";

    public static string ScraperMetrics()
        => $"{Root}:admin:scrapers:metrics";

    public static string SystemMetrics()
        => $"{Root}:admin:system:metrics";

    public static string SidebarSystemStatus()
        => $"{Root}:admin:system:sidebar";

    // ----- Data quality -----
    public static string QualityAssessment(int listingId)
        => $"{Root}:listing:{listingId}:quality:assessment";

    public static string QualityReport(DateTime start, DateTime end, string? source)
        => $"{Root}:quality:report:{start:yyyyMMdd}:{end:yyyyMMdd}:{source ?? "all"}";

    public static string QualityTrends(int days)
        => $"{Root}:quality:trends:{days}";

    // ----- Deals -----
    public static string Deals(int limit, string? segmentKey)
        => $"{Root}:segment:{Seg(segmentKey)}:deals:{limit}";

    // ----- Invalidation patterns (match RemoveByPatternAsync) -----
    public static string UserScopePattern(int userId) => $"{Root}:user:{userId}:*";
    public static string ListingScopePattern(int listingId) => $"{Root}:listing:{listingId}:*";
    public static string SegmentScopePattern(string segmentKey) => $"{Root}:segment:{segmentKey}:*";
    public static string MarketScopePattern() => $"{Root}:market:*";
    public static string AdminScopePattern() => $"{Root}:admin:*";
    public static string QualityScopePattern() => $"{Root}:quality:*";
    public static string AllPattern() => $"{Root}:*";

    private static string Seg(string? segmentKey)
    {
        if (string.IsNullOrWhiteSpace(segmentKey)) return "all";
        if (segmentKey.Length <= 32) return segmentKey;
        // stable short hash so keys stay bounded for long composite filters
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(segmentKey));
        return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
    }
}
