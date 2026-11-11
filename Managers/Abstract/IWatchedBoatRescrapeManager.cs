using SailNexus.Engines.Abstract;

namespace SailNexus.Managers.Abstract;

public class WatchRescrapeResult
{
    public int TotalWatchedListings { get; set; }
    public int DueForRescrape { get; set; }
    public int DispatchedCount { get; set; }
    public int SkippedCount { get; set; }
    public int ErrorCount { get; set; }
    public Dictionary<string, int> DomainCounts { get; set; } = new();
}

public class WatchScrapeStatusDto
{
    public int BoatListingId { get; set; }
    public DateTime? LastScrapedAt { get; set; }
    public DateTime? NextScrapeAt { get; set; }
    public int WatcherCount { get; set; }
    public string PriorityTier { get; set; } = "Standard";
}

public interface IWatchedBoatRescrapeManager
{
    Task<WatchRescrapeResult> ProcessWatchedBoatsAsync(CancellationToken cancellationToken = default);
    Task<WatchScrapeStatusDto?> GetWatchStatusAsync(int boatListingId, CancellationToken cancellationToken = default);
    Task<bool> ForceRescrapeAsync(int boatListingId, CancellationToken cancellationToken = default);
}
