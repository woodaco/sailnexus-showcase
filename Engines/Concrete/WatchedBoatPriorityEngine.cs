using SailNexus.Engines.Abstract;

namespace SailNexus.Engines.Concrete;

public class WatchedBoatPriorityEngine : IWatchedBoatPriorityEngine
{
    public WatchPriorityTier CalculatePriorityTier(
        int watcherCount,
        bool hasRecentPriceChange,
        DateTime? lastActivityDate,
        WatchPriorityThresholds thresholds)
    {
        // Hot: many watchers or recent price movement
        if (watcherCount >= thresholds.HotWatcherThreshold || hasRecentPriceChange)
            return WatchPriorityTier.Hot;

        // Cold: no alert/favorite activity in N days
        if (lastActivityDate.HasValue)
        {
            var daysSinceActivity = (DateTime.UtcNow - lastActivityDate.Value).TotalDays;
            if (daysSinceActivity >= thresholds.ColdDaysWithoutActivity)
                return WatchPriorityTier.Cold;
        }

        return WatchPriorityTier.Standard;
    }

    public DateTime CalculateNextScrapeTime(
        WatchPriorityTier tier,
        DateTime? lastScrapedAt,
        WatchPriorityThresholds thresholds)
    {
        var intervalMinutes = tier switch
        {
            WatchPriorityTier.Hot => thresholds.HotIntervalMinutes,
            WatchPriorityTier.Standard => thresholds.StandardIntervalMinutes,
            WatchPriorityTier.Cold => thresholds.ColdIntervalMinutes,
            _ => thresholds.StandardIntervalMinutes
        };

        // If never scraped, schedule immediately
        if (!lastScrapedAt.HasValue)
            return DateTime.UtcNow;

        return lastScrapedAt.Value.AddMinutes(intervalMinutes);
    }

    public bool IsDueForRescrape(DateTime? nextScrapeAt, DateTime utcNow)
    {
        // Never scheduled = due immediately
        if (!nextScrapeAt.HasValue)
            return true;

        return nextScrapeAt.Value <= utcNow;
    }

    public List<List<WatchedBoatPriorityInfo>> GroupByDomain(
        List<WatchedBoatPriorityInfo> boats,
        int maxBatchSize)
    {
        // Order by priority tier (Hot first), then by next scrape time
        var ordered = boats
            .OrderBy(b => b.Tier)
            .ThenBy(b => b.NextWatchScrapeAt ?? DateTime.MinValue)
            .Take(maxBatchSize)
            .ToList();

        // Group by domain
        var groups = ordered
            .GroupBy(b => ExtractDomain(b.SourceUrl))
            .Select(g => g.ToList())
            .ToList();

        return groups;
    }

    public string ExtractDomain(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        try
        {
            var uri = new Uri(url);
            return uri.Host.ToLowerInvariant();
        }
        catch (UriFormatException)
        {
            return string.Empty;
        }
    }
}
