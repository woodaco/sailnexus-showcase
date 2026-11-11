namespace SailNexus.Services.Analytics;

/// <summary>
/// Central TTL registry for every cache entry written by the analytics subsystem.
/// All <see cref="SailNexus.Infrastructure.ICacheService"/> calls under Managers/Services
/// with an analytics concern MUST use one of these constants — no inline TimeSpans.
/// </summary>
/// <remarks>
/// Invalidation hooks live on <see cref="IAnalyticsCacheInvalidator"/>. TTLs here
/// are the upper bound for freshness when no explicit invalidation fires.
/// </remarks>
public static class AnalyticsCachePolicy
{
    public static readonly TimeSpan MarketInsights = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MarketStatistics = TimeSpan.FromHours(1);
    public static readonly TimeSpan MarketSentiment = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MarketContextNarrative = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MarketDashboard = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan MarketTrends = TimeSpan.FromHours(1);
    public static readonly TimeSpan MarketSegments = TimeSpan.FromHours(4);
    public static readonly TimeSpan PricePrediction = TimeSpan.FromHours(2);
    public static readonly TimeSpan InventoryAnalysis = TimeSpan.FromHours(1);
    public static readonly TimeSpan SeasonalPatterns = TimeSpan.FromHours(24);

    public static readonly TimeSpan UserKpis = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan UserWatchlistMovers = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan UserAnalyticsSummary = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan DailyMetrics = TimeSpan.FromHours(1);
    public static readonly TimeSpan TopPerformers = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan GrowthForecast = TimeSpan.FromHours(2);
    public static readonly TimeSpan MarketAlerts = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan SystemMetrics = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan SidebarSystemStatus = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan AdminOverview = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan ScraperMetrics = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan DataQualityAssessment = TimeSpan.FromHours(1);
    public static readonly TimeSpan DataQualityReport = TimeSpan.FromHours(6);
    public static readonly TimeSpan DataQualityTrends = TimeSpan.FromHours(6);

    public static readonly TimeSpan Deals = TimeSpan.FromMinutes(5);
}
