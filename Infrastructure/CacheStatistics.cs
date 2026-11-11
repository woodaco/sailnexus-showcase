namespace SailNexus.Infrastructure;

public class CacheStatistics
{
    // Basic cache metrics
    public long TotalRequests => HitCount + MissCount;
    public long HitCount { get; set; }
    public long MissCount { get; set; }
    public double HitRate => TotalRequests > 0 ? (double)HitCount / TotalRequests : 0;
    public double MissRate => TotalRequests > 0 ? (double)MissCount / TotalRequests : 0;

    // Memory and storage metrics
    public long MemoryUsageBytes { get; set; }

    // Key and item counts
    public long TotalKeys { get; set; }

    // Operation counts
    public long Sets { get; set; }
    public long Removes { get; set; }
    public long Clears { get; set; }
    public long ExpirationCount { get; set; }
    public long EvictionCount { get; set; }

    // Performance metrics
    public TimeSpan AverageResponseTime { get; set; }

    // Pattern and categorization
    public Dictionary<string, long> KeysByPrefix { get; set; } = new();
    public Dictionary<string, long> KeysByPattern { get; set; } = new();
    public Dictionary<string, long> CategoryStats { get; set; } = new();

    // Timestamps
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}

