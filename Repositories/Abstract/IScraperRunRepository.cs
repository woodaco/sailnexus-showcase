using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IScraperRunRepository : IGenericRepository<ScraperRun>
{
    // Specialized methods specific to scraper run operations
    Task<ScraperRun?> GetByIdWithConfigurationAsync(int runId, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetByScraperConfigurationIdAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetByScraperConfigurationIdAsync(int scraperId, int take, CancellationToken cancellationToken = default);
    Task<ScraperRun?> GetLatestRunForScraperAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRecentRunsAsync(int hours, CancellationToken cancellationToken = default);
    Task<(List<ScraperRun> Items, int TotalCount)> GetRecentRunsPagedAsync(int hours, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<(List<ScraperRun> Items, int TotalCount)> GetByScraperConfigurationIdPagedAsync(int scraperId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunsForExportAsync(int scraperId, DateTime? startDate, DateTime? endDate, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunsForPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunsByDomainAsync(string domain, DateTime cutoffDate, CancellationToken cancellationToken = default);
    Task<ScraperRun?> UpdateHeartbeatAsync(int scraperId, DateTime heartbeatTime, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunsWithHeartbeatsAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunningRunsAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetStaleRunsAsync(TimeSpan staleThreshold, CancellationToken cancellationToken = default);
    Task<int> MarkStaleRunsAsFailedAsync(TimeSpan staleThreshold, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRecentByScraperAsync(int scraperId, int count, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get lightweight run data for statistics aggregation (excludes LogOutput, StackTrace, Errors).
    /// </summary>
    Task<List<ScraperRunStatsProjection>> GetRunStatsProjectionAsync(int scraperId, DateTime cutoffDate, CancellationToken cancellationToken = default);
}

/// <summary>
/// Lightweight projection of ScraperRun for statistics aggregation.
/// </summary>
public class ScraperRunStatsProjection
{
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public ScraperRunStatus Status { get; set; }
    public int ItemsAdded { get; set; }
    public int ItemsUpdated { get; set; }
}
