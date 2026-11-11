using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Run queries + stats projections + performance metrics. Carved from the
/// Crud partial of the pre-split PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperRunQueryManager
{
    Task<List<ScraperRun>> GetRecentRunsAsync(int hours = 24, CancellationToken cancellationToken = default);

    Task<List<ScraperRun>> GetScraperRunsAsync(int scraperId, int take = 50, CancellationToken cancellationToken = default);

    /// <summary>Paged variant of <see cref="GetRecentRunsAsync"/> — clamps pageSize to ≤100 server-side.</summary>
    Task<(List<ScraperRun> Items, int TotalCount)> GetRecentRunsPagedAsync(int hours, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Paged variant of <see cref="GetScraperRunsAsync"/> — clamps pageSize to ≤100 server-side.</summary>
    Task<(List<ScraperRun> Items, int TotalCount)> GetScraperRunsPagedAsync(int scraperId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Lightweight projection for aggregation — excludes heavy string fields.</summary>
    Task<List<Repositories.Abstract.ScraperRunStatsProjection>> GetScraperRunStatsAsync(int scraperId, DateTime cutoffDate, CancellationToken cancellationToken = default);

    Task<ScraperPerformanceMetricsDto> GetPerformanceMetricsAsync(int scraperId, int days = 30, CancellationToken cancellationToken = default);

    Task<ScraperRun?> GetScraperRunAsync(int runId, CancellationToken cancellationToken = default);
}
