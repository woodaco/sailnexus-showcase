using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Configuration;

/// <summary>
/// 1-minute roll-up of LLM activity per server.
///
/// <para>
/// The activity stream is bounded (~15 min at peak) — for long-range
/// heatmaps, hourly dashboards, and per-day cost views we precompute
/// per-minute aggregates here so the queries never scan
/// <see cref="LlmRequestLog"/> directly.
/// </para>
///
/// <para>
/// Written by the activity-stream consumer's minute-flush job;
/// purged by a Hangfire job at &gt; 30 days.
/// </para>
///
/// <para>
/// Primary key is composite (MinuteUtc, ServerId) — declared in
/// <c>SailboatNexusContext.OnModelCreating</c>.
/// </para>
/// </summary>
public class LlmActivityMinute
{
    /// <summary>
    /// Truncated-to-minute UTC timestamp this aggregate covers.
    /// </summary>
    public DateTime MinuteUtc { get; set; }

    /// <summary>
    /// Owning <see cref="LlmServer"/> id.
    /// </summary>
    public int ServerId { get; set; }

    /// <summary>
    /// Total requests completed (success + failure) in the minute window.
    /// </summary>
    public int RequestCount { get; set; }

    /// <summary>
    /// Subset of <see cref="RequestCount"/> that ended in failure.
    /// </summary>
    public int FailureCount { get; set; }

    /// <summary>
    /// Sum of (prompt + completion) tokens across the window.
    /// </summary>
    public long TotalTokens { get; set; }

    /// <summary>
    /// Average generation time across successful requests, milliseconds.
    /// </summary>
    public double AvgGenerationMs { get; set; }

    /// <summary>
    /// Average queue wait across all requests, milliseconds.
    /// </summary>
    public double AvgQueueWaitMs { get; set; }

    /// <summary>
    /// Peak CPU percent observed inside the window.
    /// </summary>
    public double MaxCpuPct { get; set; }

    /// <summary>
    /// Peak GPU percent observed inside the window.
    /// </summary>
    public double MaxGpuPct { get; set; }

    // Navigation
    [ForeignKey(nameof(ServerId))]
    public LlmServer? Server { get; set; }
}
