using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IScraperActivityLogRepository : IGenericRepository<ScraperActivityLog>
{
    /// <summary>
    /// Get all activity logs for a specific scraper run
    /// </summary>
    Task<List<ScraperActivityLog>> GetByRunIdAsync(int runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the most recent activity log for a run
    /// </summary>
    Task<ScraperActivityLog?> GetLatestForRunAsync(int runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get activity logs for a scraper configuration within a time range
    /// </summary>
    Task<List<ScraperActivityLog>> GetByScraperIdAsync(int scraperId, DateTime? since = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get logs filtered by phase
    /// </summary>
    Task<List<ScraperActivityLog>> GetByPhaseAsync(int runId, string phase, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a summary of activity for a run (aggregated metrics)
    /// </summary>
    Task<ScraperActivitySummary> GetRunSummaryAsync(int runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bulk insert activity logs for performance
    /// </summary>
    Task BulkInsertAsync(IEnumerable<ScraperActivityLog> logs, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete old activity logs for cleanup (keep recent days)
    /// </summary>
    Task<int> DeleteOldLogsAsync(int keepDays = 30, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent activity across all scrapers
    /// </summary>
    Task<List<ScraperActivityLog>> GetRecentActivityAsync(int count = 100, CancellationToken cancellationToken = default);
}

/// <summary>
/// Summary of scraper activity for a run
/// </summary>
public class ScraperActivitySummary
{
    public int RunId { get; set; }
    public int TotalLogEntries { get; set; }
    public DateTime? FirstActivity { get; set; }
    public DateTime? LastActivity { get; set; }
    public TimeSpan TotalDuration { get; set; }
    public Dictionary<string, int> PhaseBreakdown { get; set; } = new();
    public int TotalItemsProcessed { get; set; }
    public int TotalItemsFailed { get; set; }
    public decimal AverageQualityScore { get; set; }
    public int TotalPagesLoaded { get; set; }
    public long TotalBytesDownloaded { get; set; }
    public int TotalErrorsEncountered { get; set; }
}
