namespace SailNexus.DTOs.Analytics;

/// <summary>
/// 202 Accepted payload for the async analytics warm-up endpoint (W7-14).
/// Clients use <see cref="StatusUrl"/> (or hit the status endpoint with
/// <see cref="JobId"/>) to poll progress.
/// </summary>
public sealed class AnalyticsWarmupAcceptedResponse
{
    /// <summary>
    /// Stable id used in the Redis status key. Pass to
    /// <c>GET /api/admin/analytics/warmup/{jobId}/status</c>.
    /// </summary>
    public string JobId { get; set; } = string.Empty;

    /// <summary>
    /// Hangfire's internal job id for the enqueued task. Useful for
    /// cross-referencing with the Hangfire dashboard.
    /// </summary>
    public string HangfireJobId { get; set; } = string.Empty;

    /// <summary>
    /// Resolved URL the client should poll for progress.
    /// </summary>
    public string StatusUrl { get; set; } = string.Empty;

    public DateTime EnqueuedAt { get; set; } = DateTime.UtcNow;
}
