namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Scraper-fleet + host performance aggregates for the admin performance
/// dashboard. Run statistics are computed over the trailing window named by
/// <see cref="Period"/>; host statistics are point-in-time process / disk
/// samples taken when the request is served.
/// </summary>
public class PerformanceMetrics
{
    /// <summary>Aggregation window for the run statistics, e.g. "7d".</summary>
    public string Period { get; set; } = "7d";

    /// <summary>Average run duration in seconds over the window.</summary>
    public double AverageRunSeconds { get; set; }

    /// <summary>95th-percentile run duration in seconds over the window.</summary>
    public double P95RunSeconds { get; set; }

    /// <summary>99th-percentile run duration in seconds over the window.</summary>
    public double P99RunSeconds { get; set; }

    /// <summary>Items processed per run-hour over the window.</summary>
    public int Throughput { get; set; }

    /// <summary>Percentage of runs in the window that failed.</summary>
    public double ErrorRate { get; set; }

    /// <summary>Average scraper runs per day over the window.</summary>
    public double RunsPerDay { get; set; }

    /// <summary>Backend process CPU usage %, averaged over process lifetime.</summary>
    public double SystemLoad { get; set; }

    /// <summary>Backend process working set as % of available memory (cgroup-aware).</summary>
    public double MemoryUsage { get; set; }

    /// <summary>Highest used-space % across fixed drives.</summary>
    public double DiskUsage { get; set; }

    /// <summary>Backend process uptime in seconds.</summary>
    public double UptimeSeconds { get; set; }

    public List<ScraperPerformance> ScraperPerformance { get; set; } = new();
}
