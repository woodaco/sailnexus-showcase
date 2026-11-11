namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for cache durations throughout the application.
/// All cache TTLs should be defined here, not hardcoded.
/// </summary>
public class CacheConfiguration
{
    public int Id { get; set; }

    #region Configuration Cache

    /// <summary>
    /// Minutes to cache LLM configuration.
    /// Default: 5 minutes.
    /// </summary>
    public int LlmConfigCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes to cache subscription limits.
    /// Default: 1 minute.
    /// </summary>
    public int SubscriptionLimitsCacheMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes to cache admin subscription data.
    /// Default: 5 minutes.
    /// </summary>
    public int AdminSubscriptionCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes to cache database configuration.
    /// Default: 5 minutes.
    /// </summary>
    public int DatabaseConfigCacheMinutes { get; set; } = 5;

    #endregion

    #region Data Cache

    /// <summary>
    /// Hours to cache IP geolocation data.
    /// Default: 24 hours.
    /// </summary>
    public int IpGeolocationCacheHours { get; set; } = 24;

    /// <summary>
    /// Hours to cache boat discovery data.
    /// Default: 1 hour.
    /// </summary>
    public int BoatDiscoveryCacheHours { get; set; } = 1;

    /// <summary>
    /// Hours to cache password breach check results.
    /// Default: 1 hour.
    /// </summary>
    public int PasswordBreachCacheHours { get; set; } = 1;

    #endregion

    #region Recommendation Cache

    /// <summary>
    /// Minutes to cache recommendation hub data.
    /// Default: 15 minutes.
    /// </summary>
    public int RecommendationHubCacheMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes to cache memory-level recommendations.
    /// Default: 10 minutes.
    /// </summary>
    public int RecommendationMemoryCacheMinutes { get; set; } = 10;

    /// <summary>
    /// Hours to cache Redis-level recommendations.
    /// Default: 1 hour.
    /// </summary>
    public int RecommendationRedisCacheHours { get; set; } = 1;

    #endregion

    #region LLM Cache

    /// <summary>
    /// Minutes to cache market context for LLM.
    /// Default: 15 minutes.
    /// </summary>
    public int LlmMarketContextCacheMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes to cache recommendation insights.
    /// Default: 10 minutes.
    /// </summary>
    public int LlmRecommendationInsightsCacheMinutes { get; set; } = 10;

    /// <summary>
    /// Hours to cache AI analysis results.
    /// Default: 1 hour.
    /// </summary>
    public int LlmAiAnalysisCacheHours { get; set; } = 1;

    /// <summary>
    /// Hours to cache boat research results.
    /// Default: 24 hours.
    /// </summary>
    public int LlmBoatResearchCacheHours { get; set; } = 24;

    /// <summary>
    /// Minutes for default LLM cache.
    /// Default: 30 minutes.
    /// </summary>
    public int LlmDefaultCacheMinutes { get; set; } = 30;

    #endregion

    #region Security Cache

    /// <summary>
    /// Hours to cache security metrics.
    /// Default: 24 hours.
    /// </summary>
    public int SecurityMetricsCacheHours { get; set; } = 24;

    /// <summary>
    /// Minutes to cache MFA setup secrets.
    /// Default: 10 minutes.
    /// </summary>
    public int MfaSetupSecretCacheMinutes { get; set; } = 10;

    /// <summary>
    /// Minutes to cache MFA challenges.
    /// Default: 5 minutes.
    /// </summary>
    public int MfaChallengeCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Hours to cache MFA failure counts.
    /// Default: 1 hour.
    /// </summary>
    public int MfaFailureCacheHours { get; set; } = 1;

    #endregion

    #region Statistics Cache

    /// <summary>
    /// Minutes to cache job statistics.
    /// Default: 5 minutes.
    /// </summary>
    public int JobStatisticsCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Hours to cache rate limiting statistics.
    /// Default: 1 hour.
    /// </summary>
    public int RateLimitStatsCacheHours { get; set; } = 1;

    /// <summary>
    /// Hours to cache semantic intelligence configuration.
    /// Default: 24 hours.
    /// </summary>
    public int SemanticConfigCacheHours { get; set; } = 24;

    #endregion

    #region Dashboard Cache

    /// <summary>
    /// Minutes to cache dashboard data per user.
    /// Default: 5 minutes.
    /// </summary>
    public int DashboardCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes to cache activity timeline per user.
    /// Default: 5 minutes.
    /// </summary>
    public int ActivityTimelineCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes to cache recent views per user.
    /// Default: 5 minutes.
    /// </summary>
    public int RecentViewsCacheMinutes { get; set; } = 5;

    #endregion

    #region Analytics Cache

    /// <summary>
    /// Minutes to cache market alerts.
    /// Default: 30 minutes.
    /// </summary>
    public int MarketAlertsCacheMinutes { get; set; } = 30;

    /// <summary>
    /// Minutes to cache top performers data.
    /// Default: 60 minutes.
    /// </summary>
    public int TopPerformersCacheMinutes { get; set; } = 60;

    /// <summary>
    /// Hours to cache market trends data.
    /// Default: 6 hours.
    /// </summary>
    public int MarketTrendsCacheHours { get; set; } = 6;

    #endregion

    #region Search Cache

    /// <summary>
    /// Hours to cache location search results.
    /// Default: 4 hours.
    /// </summary>
    public int LocationSearchCacheHours { get; set; } = 4;

    /// <summary>
    /// Hours to cache enum metadata (only changes on app restart).
    /// Default: 24 hours.
    /// </summary>
    public int EnumMetadataCacheHours { get; set; } = 24;

    #endregion

    #region Scraper Cache

    /// <summary>
    /// Minutes to cache scraper status updates.
    /// Default: 1 minute.
    /// </summary>
    public int ScraperStatusCacheMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes to cache scraper health data.
    /// Default: 15 minutes.
    /// </summary>
    public int ScraperHealthCacheMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes to cache price update timestamps.
    /// Default: 10 minutes.
    /// </summary>
    public int PriceUpdateTimestampCacheMinutes { get; set; } = 10;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
