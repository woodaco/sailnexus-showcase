namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Lifecycle states for an async analytics warm-up run (W7-14). The SPA
/// polls until <see cref="AnalyticsWarmupState.Succeeded"/>,
/// <see cref="CompletedWithErrors"/>, or <see cref="Failed"/>.
/// </summary>
public enum AnalyticsWarmupState
{
    Queued,
    Running,
    Succeeded,
    CompletedWithErrors,
    Failed,
}

/// <summary>
/// Snapshot returned by
/// <c>GET /api/admin/analytics/warmup/{jobId}/status</c>. Mirrors the same
/// per-step completion flags the synchronous endpoint used to return, plus a
/// lifecycle <see cref="State"/> and timestamps for client-side progress UI.
/// </summary>
public sealed class AnalyticsWarmupStatus
{
    public string JobId { get; set; } = string.Empty;
    public AnalyticsWarmupState State { get; set; } = AnalyticsWarmupState.Queued;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Per-step progress and accumulated error list. Same shape the
    /// synchronous warm-up returned so the SPA can keep its existing UI.
    /// </summary>
    public AnalyticsWarmupResponse Progress { get; set; } = new();
}
