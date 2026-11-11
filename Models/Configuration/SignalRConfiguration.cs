namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for SignalR hub limits, throttling, and connection management.
/// All SignalR-related settings should be defined here, not hardcoded in hubs.
/// </summary>
public class SignalRConfiguration
{
    public int Id { get; set; }

    #region Connection Limits

    /// <summary>
    /// Maximum SignalR connections allowed per user.
    /// Default: 10 connections.
    /// </summary>
    public int MaxConnectionsPerUser { get; set; } = 10;

    /// <summary>
    /// Maximum admin connections to scheduling hub.
    /// Default: 20 connections.
    /// </summary>
    public int MaxAdminConnections { get; set; } = 20;

    /// <summary>
    /// Connection activity timeout in minutes before considered inactive.
    /// Default: 30 minutes.
    /// </summary>
    public int ConnectionActivityTimeoutMinutes { get; set; } = 30;

    /// <summary>
    /// Minutes before a connection tracking entry is considered stale and cleaned up.
    /// Used by NotificationHub, SchedulingHub, and RecommendationHub for dictionary cleanup.
    /// Default: 60 minutes.
    /// </summary>
    public int StaleConnectionThresholdMinutes { get; set; } = 60;

    #endregion

    #region Message Rate Limiting

    /// <summary>
    /// Maximum messages per minute for scraper hub.
    /// Default: 1000 messages/minute.
    /// </summary>
    public int ScraperHubMaxMessagesPerMinute { get; set; } = 1000;

    /// <summary>
    /// Minimum seconds between price updates to prevent spam.
    /// Default: 30 seconds.
    /// </summary>
    public int PriceUpdateThrottleSeconds { get; set; } = 30;

    /// <summary>
    /// Minimum seconds between scraper status updates.
    /// Default: 2 seconds.
    /// </summary>
    public int ScraperStatusThrottleSeconds { get; set; } = 2;

    /// <summary>
    /// Minutes to cache recommendation updates.
    /// Default: 5 minutes.
    /// </summary>
    public int RecommendationCacheMinutes { get; set; } = 5;

    #endregion

    #region Price Update Hub

    /// <summary>
    /// Percentage threshold for significant price changes (as decimal, e.g., 0.05 = 5%).
    /// Default: 0.05 (5%).
    /// </summary>
    public decimal SignificantPriceChangeThreshold { get; set; } = 0.05m;

    /// <summary>
    /// Circuit breaker threshold for price update failures.
    /// Default: 5 failures.
    /// </summary>
    public int PriceUpdateCircuitBreakerThreshold { get; set; } = 5;

    /// <summary>
    /// Circuit breaker timeout in minutes for price updates.
    /// Default: 1 minute.
    /// </summary>
    public int PriceUpdateCircuitBreakerTimeoutMinutes { get; set; } = 1;

    #endregion

    #region Idempotency

    /// <summary>
    /// Maximum idempotency keys to cache for callback deduplication.
    /// Default: 10000 keys.
    /// </summary>
    public int MaxIdempotencyKeys { get; set; } = 10000;

    /// <summary>
    /// TTL in minutes for idempotency keys.
    /// Default: 60 minutes.
    /// </summary>
    public int IdempotencyKeyTtlMinutes { get; set; } = 60;

    /// <summary>
    /// Minutes before stale idempotency keys are cleaned up.
    /// Default: 2 minutes.
    /// </summary>
    public int IdempotencyKeyCleanupMinutes { get; set; } = 2;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
