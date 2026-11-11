namespace SailNexus.Engines.Abstract;

public enum WatchPriorityTier
{
    Hot,
    Standard,
    Cold
}

public class WatchedBoatPriorityInfo
{
    public int BoatListingId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public int WatcherCount { get; set; }
    public bool HasRecentPriceChange { get; set; }
    public DateTime? LastActivityDate { get; set; }
    public DateTime? LastWatchScrapedAt { get; set; }
    public DateTime? NextWatchScrapeAt { get; set; }
    public WatchPriorityTier Tier { get; set; }
}

public class WatchPriorityThresholds
{
    public int HotWatcherThreshold { get; set; }
    public int ColdDaysWithoutActivity { get; set; }
    public int HotIntervalMinutes { get; set; }
    public int StandardIntervalMinutes { get; set; }
    public int ColdIntervalMinutes { get; set; }
}

public interface IWatchedBoatPriorityEngine
{
    WatchPriorityTier CalculatePriorityTier(
        int watcherCount,
        bool hasRecentPriceChange,
        DateTime? lastActivityDate,
        WatchPriorityThresholds thresholds);

    DateTime CalculateNextScrapeTime(
        WatchPriorityTier tier,
        DateTime? lastScrapedAt,
        WatchPriorityThresholds thresholds);

    bool IsDueForRescrape(DateTime? nextScrapeAt, DateTime utcNow);

    List<List<WatchedBoatPriorityInfo>> GroupByDomain(
        List<WatchedBoatPriorityInfo> boats,
        int maxBatchSize);

    string ExtractDomain(string url);
}
