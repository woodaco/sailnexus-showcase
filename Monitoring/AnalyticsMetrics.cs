using Prometheus;

namespace SailNexus.Monitoring;

/// <summary>
/// Prometheus metric singletons for the analytics subsystem. All analytics
/// controllers, managers, jobs, and cache wrappers emit through these.
/// </summary>
public static class AnalyticsMetrics
{
    public static readonly Counter RequestsTotal = Metrics.CreateCounter(
        "analytics_requests_total",
        "Total analytics API requests.",
        new CounterConfiguration { LabelNames = new[] { "endpoint", "status" } });

    public static readonly Counter CacheHitTotal = Metrics.CreateCounter(
        "analytics_cache_hit_total",
        "Total analytics cache hits.",
        new CounterConfiguration { LabelNames = new[] { "key_prefix" } });

    public static readonly Counter CacheMissTotal = Metrics.CreateCounter(
        "analytics_cache_miss_total",
        "Total analytics cache misses.",
        new CounterConfiguration { LabelNames = new[] { "key_prefix" } });

    public static readonly Histogram QueryDurationSeconds = Metrics.CreateHistogram(
        "analytics_query_duration_seconds",
        "Analytics query duration.",
        new HistogramConfiguration
        {
            LabelNames = new[] { "method" },
            Buckets = Histogram.ExponentialBuckets(0.01, 2, 12)
        });

    public static readonly Histogram JobDurationSeconds = Metrics.CreateHistogram(
        "analytics_job_duration_seconds",
        "Analytics background-job duration.",
        new HistogramConfiguration { LabelNames = new[] { "job" } });

    public static readonly Counter JobErrorsTotal = Metrics.CreateCounter(
        "analytics_job_errors_total",
        "Analytics background-job errors.",
        new CounterConfiguration { LabelNames = new[] { "job" } });
}
