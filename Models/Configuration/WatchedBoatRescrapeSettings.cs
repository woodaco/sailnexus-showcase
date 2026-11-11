namespace SailNexus.Models.Configuration;

public class WatchedBoatRescrapeSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Cron schedule for the recurring job (default: every 15 minutes)
    /// </summary>
    public string CronSchedule { get; set; } = "*/15 * * * *";

    /// <summary>
    /// Rescrape interval for hot-tier listings (3+ watchers or recent price change)
    /// </summary>
    public int HotIntervalMinutes { get; set; } = 240;

    /// <summary>
    /// Rescrape interval for standard-tier listings
    /// </summary>
    public int StandardIntervalMinutes { get; set; } = 720;

    /// <summary>
    /// Rescrape interval for cold-tier listings (no recent activity)
    /// </summary>
    public int ColdIntervalMinutes { get; set; } = 1440;

    /// <summary>
    /// Minimum watcher count to qualify as hot tier
    /// </summary>
    public int HotWatcherThreshold { get; set; } = 3;

    /// <summary>
    /// Days without alert/favorite activity before a listing becomes cold tier
    /// </summary>
    public int ColdDaysWithoutActivity { get; set; } = 14;

    /// <summary>
    /// Maximum number of URLs to process per job run
    /// </summary>
    public int MaxBatchSize { get; set; } = 50;

    /// <summary>
    /// Maximum number of distinct domains to scrape concurrently in a single run
    /// </summary>
    public int MaxConcurrentDomains { get; set; } = 3;

    /// <summary>
    /// Delay in milliseconds between requests to the same domain
    /// </summary>
    public int DomainDelayMs { get; set; } = 2000;

    /// <summary>
    /// Minimum interval in minutes before allowing a force-rescrape on the same listing
    /// </summary>
    public int ForceRescrapeMinIntervalMinutes { get; set; } = 30;
}
