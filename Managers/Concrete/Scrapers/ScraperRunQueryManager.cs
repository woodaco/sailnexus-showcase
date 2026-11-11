using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Run queries + stats projections + performance metrics. Pure repo
/// delegation + an in-process aggregation pass for performance metrics.
/// Carved from PythonScraperManager.Crud.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperRunQueryManager : IScraperRunQueryManager
{
    private readonly IScraperRunRepository _runRepo;

    public ScraperRunQueryManager(IScraperRunRepository runRepo)
    {
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
    }

    public async Task<List<ScraperRun>> GetRecentRunsAsync(int hours = 24, CancellationToken cancellationToken = default) => await _runRepo.GetRecentRunsAsync(hours);

    public async Task<List<ScraperRun>> GetScraperRunsAsync(int scraperId, int take = 50, CancellationToken cancellationToken = default) => await _runRepo.GetByScraperConfigurationIdAsync(scraperId, take);

    public async Task<(List<ScraperRun> Items, int TotalCount)> GetRecentRunsPagedAsync(int hours, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        return await _runRepo.GetRecentRunsPagedAsync(hours, page, pageSize);
    }

    public async Task<(List<ScraperRun> Items, int TotalCount)> GetScraperRunsPagedAsync(int scraperId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        return await _runRepo.GetByScraperConfigurationIdPagedAsync(scraperId, page, pageSize);
    }

    public async Task<List<ScraperRunStatsProjection>> GetScraperRunStatsAsync(int scraperId, DateTime cutoffDate, CancellationToken cancellationToken = default) => await _runRepo.GetRunStatsProjectionAsync(scraperId, cutoffDate);

    public async Task<ScraperPerformanceMetricsDto> GetPerformanceMetricsAsync(int scraperId, int days = 30, CancellationToken cancellationToken = default)
    {
        var endDate = DateTime.UtcNow;
        var startDate = endDate.AddDays(-days);

        var runs = await _runRepo.GetRunsForPeriodAsync(startDate, endDate);
        var scraperRuns = runs.Where(r => r.ScraperConfigurationId == scraperId).ToList();

        var totalRuns = scraperRuns.Count;
        var successfulRuns = scraperRuns.Count(r => r.Status == ScraperRunStatus.Completed);
        var failedRuns = totalRuns - successfulRuns;
        var successRate = totalRuns > 0 ? (double)successfulRuns / totalRuns * 100 : 0;

        var totalListings = scraperRuns.Sum(r => r.ItemsAdded + r.ItemsUpdated);
        var avgListingsPerRun = totalRuns > 0 ? totalListings / totalRuns : 0;

        var avgDuration = scraperRuns.Any(r => r.Duration.HasValue)
            ? TimeSpan.FromMilliseconds(scraperRuns.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalMilliseconds))
            : TimeSpan.Zero;

        var lastSuccessfulRun = scraperRuns
            .Where(r => r.Status == ScraperRunStatus.Completed)
            .OrderByDescending(r => r.EndTime)
            .FirstOrDefault()?.EndTime;

        return new ScraperPerformanceMetricsDto
        {
            ScraperConfigurationId = scraperId,
            TotalRuns = totalRuns,
            SuccessfulRuns = successfulRuns,
            FailedRuns = failedRuns,
            SuccessRate = successRate,
            TotalListings = totalListings,
            AverageListingsPerRun = avgListingsPerRun,
            AverageRunDuration = avgDuration,
            LastSuccessfulRun = lastSuccessfulRun,
            ErrorCounts = new Dictionary<string, int>()
        };
    }

    public async Task<ScraperRun?> GetScraperRunAsync(int runId, CancellationToken cancellationToken = default) => await _runRepo.GetByIdAsync(runId);
}
