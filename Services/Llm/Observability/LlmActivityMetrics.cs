using Prometheus;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Prometheus metric singletons for the LLM activity pipeline. Owned by
/// <see cref="LlmActivityStreamConsumerService"/>; surfaced under
/// <c>/metrics</c> alongside the rest of the SailNexus telemetry.
///
/// <para>
/// Metric naming follows the <c>llm_activity_*</c> prefix so a single
/// dashboard query picks up every stage of the pipeline:
/// <list type="bullet">
///   <item><b>events_total</b> — every envelope read off the stream,
///         labeled by kind and outcome (applied / dedup / dropped /
///         dlq).</item>
///   <item><b>xautoclaim_total</b> — messages reclaimed from dead
///         consumers via the housekeeping XAUTOCLAIM tick.</item>
///   <item><b>dlq_total</b> — messages moved to <c>llm:activity:dlq</c>
///         after exceeding the redelivery budget.</item>
///   <item><b>fanout_duration_seconds</b> — wall time for the
///         per-event SignalR fan-out (group send count is captured
///         indirectly via subscriber gauges).</item>
///   <item><b>persist_duration_seconds</b> — wall time for the
///         per-terminal-event DB write on <see cref="Models.Configuration.LlmRequestLog"/>.</item>
///   <item><b>rollup_flush_total</b> — buckets persisted to
///         <see cref="Models.Configuration.LlmActivityMinute"/> per
///         flush tick, labeled by outcome (success / failure /
///         requeued).</item>
///   <item><b>rollup_pending</b> — gauge: in-memory roll-up bucket
///         count at scrape time. A non-zero steady-state value during
///         idle periods means the flusher is stuck.</item>
///   <item><b>hub_subscribers</b> — gauge: live SignalR group
///         membership (LlmAll / LlmServer:* / LlmCaller:*) summed
///         across connections.</item>
/// </list>
/// </para>
/// </summary>
public static class LlmActivityMetrics
{
    public static readonly Counter EventsTotal = Metrics.CreateCounter(
        "llm_activity_events_total",
        "LLM activity envelopes processed off the Redis stream.",
        new CounterConfiguration { LabelNames = new[] { "kind", "outcome" } });

    public static readonly Counter XAutoClaimTotal = Metrics.CreateCounter(
        "llm_activity_xautoclaim_total",
        "Messages reclaimed from dead consumers via XAUTOCLAIM housekeeping.");

    public static readonly Counter DlqTotal = Metrics.CreateCounter(
        "llm_activity_dlq_total",
        "Envelopes moved to the LLM activity DLQ after exceeding redelivery budget.");

    public static readonly Histogram FanoutDurationSeconds = Metrics.CreateHistogram(
        "llm_activity_fanout_duration_seconds",
        "Wall time for SignalR fan-out of one LLM activity event.",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.0005, 2, 12) // 0.5ms → ~2s
        });

    public static readonly Histogram PersistDurationSeconds = Metrics.CreateHistogram(
        "llm_activity_persist_duration_seconds",
        "Wall time for persisting one terminal LLM request log row.",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.001, 2, 14) // 1ms → ~16s
        });

    public static readonly Counter RollupFlushTotal = Metrics.CreateCounter(
        "llm_activity_rollup_flush_total",
        "Roll-up bucket flushes to the LlmActivityMinutes table.",
        new CounterConfiguration { LabelNames = new[] { "outcome" } });

    public static readonly Gauge RollupPending = Metrics.CreateGauge(
        "llm_activity_rollup_pending",
        "In-memory roll-up buckets awaiting flush.");

    public static readonly Gauge HubSubscribers = Metrics.CreateGauge(
        "llm_activity_hub_subscribers",
        "Connected SignalR clients subscribed to LLM activity.",
        new GaugeConfiguration { LabelNames = new[] { "scope" } });

    public static readonly Counter SynthLostTotal = Metrics.CreateCounter(
        "llm_activity_synth_lost_total",
        "Synthesized request_failed(reason=lost) envelopes emitted by the housekeeping sweep.");

    public static readonly Counter SnapshotFetchTotal = Metrics.CreateCounter(
        "llm_activity_snapshot_fetch_total",
        "Snapshot REST endpoint reads.",
        new CounterConfiguration { LabelNames = new[] { "endpoint" } });
}
