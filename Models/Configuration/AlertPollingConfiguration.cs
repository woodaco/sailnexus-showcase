namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for alert polling intervals and background service timing.
/// All alert service timing should be defined here, not hardcoded.
/// </summary>
public class AlertPollingConfiguration
{
    public int Id { get; set; }

    #region Alert Check Intervals

    /// <summary>
    /// Minutes between price alert checks.
    /// Default: 5 minutes.
    /// </summary>
    public int PriceAlertCheckIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes between user alert checks.
    /// Default: 5 minutes.
    /// </summary>
    public int UserAlertCheckIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes between smart alert checks (less frequent).
    /// Default: 15 minutes.
    /// </summary>
    public int SmartAlertCheckIntervalMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes between general alert trigger checks.
    /// Default: 5 minutes.
    /// </summary>
    public int AlertTriggerCheckIntervalMinutes { get; set; } = 5;

    #endregion

    #region Startup Delays

    /// <summary>
    /// Seconds to delay price alert service after startup.
    /// Default: 30 seconds.
    /// </summary>
    public int PriceAlertStartupDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Seconds to delay user alert service after startup.
    /// Default: 30 seconds.
    /// </summary>
    public int UserAlertStartupDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Seconds to delay smart alert service after startup.
    /// Default: 60 seconds.
    /// </summary>
    public int SmartAlertStartupDelaySeconds { get; set; } = 60;

    /// <summary>
    /// Seconds to delay general alert service after startup.
    /// Default: 10 seconds.
    /// </summary>
    public int AlertTriggerStartupDelaySeconds { get; set; } = 10;

    #endregion

    #region Notification Digest

    /// <summary>
    /// Minutes between notification digest batch compilation.
    /// Default: 1 minute.
    /// </summary>
    public int DigestBatchIntervalMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes to delay notification digest service after startup.
    /// Default: 1 minute.
    /// </summary>
    public int DigestStartupDelayMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes to wait on error before retry in digest service.
    /// Default: 5 minutes.
    /// </summary>
    public int DigestErrorRetryMinutes { get; set; } = 5;

    #endregion

    #region Monitoring Intervals

    /// <summary>
    /// Minutes between scraper health monitor checks.
    /// Default: 15 minutes.
    /// </summary>
    public int ScraperHealthCheckIntervalMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes to wait on health check error before retry.
    /// Default: 5 minutes.
    /// </summary>
    public int ScraperHealthErrorRetryMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes between heartbeat monitoring checks.
    /// Default: 1 minute.
    /// </summary>
    public int HeartbeatCheckIntervalMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes before a scraper is considered stale (no heartbeat).
    /// Default: 5 minutes.
    /// </summary>
    public int HeartbeatStaleThresholdMinutes { get; set; } = 5;

    /// <summary>
    /// Seconds to delay heartbeat service after startup.
    /// Default: 30 seconds.
    /// </summary>
    public int HeartbeatStartupDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Minutes of no heartbeat before warning.
    /// Default: 10 minutes.
    /// </summary>
    public int HeartbeatWarningThresholdMinutes { get; set; } = 10;

    #endregion

    #region Quality Monitoring

    /// <summary>
    /// Minutes between quality monitoring cycles.
    /// Default: 30 minutes.
    /// </summary>
    public int QualityMonitoringIntervalMinutes { get; set; } = 30;

    /// <summary>
    /// Minutes for quality alert cooldown.
    /// Default: 5 minutes.
    /// </summary>
    public int QualityAlertCooldownMinutes { get; set; } = 5;

    /// <summary>
    /// Maximum events to queue for quality monitoring.
    /// Default: 1000 events.
    /// </summary>
    public int QualityMonitoringMaxEventsInQueue { get; set; } = 1000;

    /// <summary>
    /// Maximum events to process per monitoring cycle.
    /// Default: 100 events.
    /// </summary>
    public int QualityMonitoringMaxPerCycle { get; set; } = 100;

    #endregion

    #region Metrics Aggregation

    /// <summary>
    /// Minutes between metrics aggregation cycles.
    /// Default: 1 minute.
    /// </summary>
    public int MetricsAggregationIntervalMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes between rate limiting statistics collection.
    /// Default: 1 minute.
    /// </summary>
    public int RateLimitStatsIntervalMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes between log metrics aggregation.
    /// Default: 1 minute.
    /// </summary>
    public int LogMetricsAggregationIntervalMinutes { get; set; } = 1;

    #endregion

    #region Scraper Status Polling

    /// <summary>
    /// Seconds to delay before starting status polling.
    /// Default: 30 seconds.
    /// </summary>
    public int StatusPollingStartDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Seconds between active run status polls.
    /// Default: 10 seconds.
    /// </summary>
    public int StatusPollingIntervalSeconds { get; set; } = 10;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
