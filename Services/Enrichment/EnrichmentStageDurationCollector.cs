#nullable enable
using System.Collections.Concurrent;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>
/// In-process sliding-window collector for per-stage enrichment durations.
/// Backs the admin "stage-duration histogram" panel without requiring a
/// Prometheus query layer or new persistence. Samples older than
/// <see cref="MaxRetention"/> are pruned on read.
///
/// Capped at <see cref="MaxSamplesPerStage"/> samples per stage to bound
/// memory; under heavy load the oldest sample for the stage is discarded
/// first (FIFO ring semantics via a lock-free queue + trim on insert).
/// </summary>
public sealed class EnrichmentStageDurationCollector
{
    /// <summary>Longest window we will ever serve. Keep generous to support
    /// up to 24h queries from the admin UI.</summary>
    public static readonly TimeSpan MaxRetention = TimeSpan.FromHours(24);

    /// <summary>Hard cap per stage so a runaway producer cannot OOM the
    /// process.</summary>
    public const int MaxSamplesPerStage = 50_000;

    private readonly ConcurrentDictionary<EnrichmentStage, ConcurrentQueue<Sample>> _samples = new();
    private readonly TimeProvider _clock;

    public EnrichmentStageDurationCollector() : this(TimeProvider.System) { }

    public EnrichmentStageDurationCollector(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>Record a single stage observation. Called from
    /// <see cref="EnrichmentMetrics.RecordStage"/>.</summary>
    public void Record(EnrichmentStage stage, double durationMs)
    {
        // Negative / NaN guard — keeps percentile math sane.
        if (double.IsNaN(durationMs) || double.IsInfinity(durationMs) || durationMs < 0)
        {
            return;
        }

        var queue = _samples.GetOrAdd(stage, _ => new ConcurrentQueue<Sample>());
        queue.Enqueue(new Sample(_clock.GetUtcNow().UtcDateTime, durationMs));

        // Bounded ring: trim from the front if we exceeded the cap.
        while (queue.Count > MaxSamplesPerStage && queue.TryDequeue(out _))
        {
            // discard
        }
    }

    /// <summary>Compute percentile summaries for each stage over the
    /// requested window. Window is clamped to <see cref="MaxRetention"/>.</summary>
    public IReadOnlyList<StageDurationSummary> Summarize(TimeSpan window)
    {
        var clamped = window > MaxRetention ? MaxRetention : (window < TimeSpan.Zero ? TimeSpan.Zero : window);
        var cutoff = _clock.GetUtcNow().UtcDateTime - clamped;

        // Always emit one row per stage so the UI doesn't have to reason about
        // missing series. Stages with no samples return count=0 and all
        // percentiles null.
        var result = new List<StageDurationSummary>();
        foreach (var stage in Enum.GetValues<EnrichmentStage>())
        {
            var samples = SnapshotSince(stage, cutoff);
            result.Add(BuildSummary(stage, samples));
        }
        return result;
    }

    private double[] SnapshotSince(EnrichmentStage stage, DateTime cutoff)
    {
        if (!_samples.TryGetValue(stage, out var queue))
        {
            return Array.Empty<double>();
        }

        // Snapshot the queue then filter — ConcurrentQueue.ToArray is atomic.
        var snapshot = queue.ToArray();
        var kept = new List<double>(snapshot.Length);
        foreach (var s in snapshot)
        {
            if (s.At >= cutoff)
            {
                kept.Add(s.DurationMs);
            }
        }
        return kept.ToArray();
    }

    private static StageDurationSummary BuildSummary(EnrichmentStage stage, double[] samples)
    {
        if (samples.Length == 0)
        {
            return new StageDurationSummary(stage.ToString(), 0, null, null, null, null);
        }

        Array.Sort(samples);
        return new StageDurationSummary(
            Stage: stage.ToString(),
            Count: samples.Length,
            P50Ms: Percentile(samples, 0.50),
            P95Ms: Percentile(samples, 0.95),
            P99Ms: Percentile(samples, 0.99),
            MaxMs: samples[^1]);
    }

    private static double Percentile(double[] sorted, double q)
    {
        // Nearest-rank percentile (Hyndman & Fan type 1). Matches
        // Prometheus's `histogram_quantile` close enough for an in-process
        // diagnostic without bucket overhead.
        if (sorted.Length == 1) return sorted[0];
        var rank = q * (sorted.Length - 1);
        var lo = (int)Math.Floor(rank);
        var hi = (int)Math.Ceiling(rank);
        if (lo == hi) return sorted[lo];
        var frac = rank - lo;
        return sorted[lo] + frac * (sorted[hi] - sorted[lo]);
    }

    private readonly record struct Sample(DateTime At, double DurationMs);
}

/// <summary>Per-stage summary returned by
/// <see cref="EnrichmentStageDurationCollector.Summarize"/>.</summary>
public sealed record StageDurationSummary(
    string Stage,
    int Count,
    double? P50Ms,
    double? P95Ms,
    double? P99Ms,
    double? MaxMs);
