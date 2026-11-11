namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Result of the admin-only `POST /api/admin/analytics/warmup` endpoint.
/// Tracks which Hangfire jobs ran successfully so the UI can show a
/// per-component status instead of a single pass/fail.
/// </summary>
public class AnalyticsWarmupResponse
{
    public DateTime StartedAt { get; set; }
    public int ElapsedMs { get; set; }
    public bool DailyMetricsCompleted { get; set; }
    public bool MarketTrendsCompleted { get; set; }
    public bool DealScoresCompleted { get; set; }
    public bool PriceModelRetrainCompleted { get; set; }
    public List<string> Errors { get; set; } = new();
}
