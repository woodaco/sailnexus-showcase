using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperRunRepository : GenericRepository<ScraperRun>, IScraperRunRepository
{
    public ScraperRunRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<ScraperRun?> GetByIdWithConfigurationAsync(int runId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);
    }

    public async Task<List<ScraperRun>> GetRunsForExportAsync(int scraperId, DateTime? startDate, DateTime? endDate, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(r => r.ScraperConfiguration)
            .AsQueryable();

        query = query.Where(r => r.ScraperConfigurationId == scraperId);

        if (startDate.HasValue)
            query = query.Where(r => r.StartTime >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(r => r.StartTime <= endDate.Value);

        return await query
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetRunsForPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.StartTime >= startDate && r.StartTime <= endDate)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }


    public async Task<List<ScraperRun>> GetByScraperConfigurationIdAsync(int scraperId, int take, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperConfigurationId == scraperId)
            .OrderByDescending(r => r.StartTime)
            .Take(take)
            .ToListAsync(cancellationToken);
    }


    public async Task<List<ScraperRun>> GetByScraperConfigurationIdAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperConfigurationId == scraperId)
            .OrderByDescending(r => r.StartTime)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetRecentRunsAsync(int hours, CancellationToken cancellationToken = default)
    {
        var cutoffTime = DateTime.UtcNow.AddHours(-hours);
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.StartTime >= cutoffTime)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<ScraperRun> Items, int TotalCount)> GetRecentRunsPagedAsync(int hours, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var cutoffTime = DateTime.UtcNow.AddHours(-hours);
        var baseQuery = _dbSet.Where(r => r.StartTime >= cutoffTime);
        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<(List<ScraperRun> Items, int TotalCount)> GetByScraperConfigurationIdPagedAsync(int scraperId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var baseQuery = _dbSet.Where(r => r.ScraperConfigurationId == scraperId);
        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.StartTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }


    public async Task<List<ScraperRun>> GetRunsByDomainAsync(string domain, DateTime cutoffDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperConfiguration != null &&
                       r.ScraperConfiguration.TargetUrl.Contains(domain) &&
                       r.StartTime >= cutoffDate)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<ScraperRun?> GetLatestRunForScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperConfigurationId == scraperId)
            .OrderByDescending(r => r.StartTime)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ScraperRun?> UpdateHeartbeatAsync(int scraperId, DateTime heartbeatTime, CancellationToken cancellationToken = default)
    {
        var latestRun = await _dbSet
            .Where(r => r.ScraperConfigurationId == scraperId &&
                       r.Status == ScraperRunStatus.Running)
            .OrderByDescending(r => r.StartTime)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestRun != null)
        {
            latestRun.LastHeartbeat = heartbeatTime;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return latestRun;
    }

    public async Task<List<ScraperRun>> GetRunsWithHeartbeatsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.Status == ScraperRunStatus.Running)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetRunningRunsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.Status == ScraperRunStatus.Running)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetStaleRunsAsync(TimeSpan staleThreshold, CancellationToken cancellationToken = default)
    {
        var cutoffTime = DateTime.UtcNow - staleThreshold;

        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.Status == ScraperRunStatus.Running &&
                       r.StartTime < cutoffTime &&
                       (r.LastHeartbeat == null || r.LastHeartbeat < cutoffTime))
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> MarkStaleRunsAsFailedAsync(TimeSpan staleThreshold, CancellationToken cancellationToken = default)
    {
        var cutoffTime = DateTime.UtcNow - staleThreshold;

        // Include ScraperConfiguration so we can update statistics
        var staleRuns = await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.Status == ScraperRunStatus.Running &&
                       r.StartTime < cutoffTime &&
                       (r.LastHeartbeat == null || r.LastHeartbeat < cutoffTime))
            .ToListAsync(cancellationToken);

        // Track which scrapers have been updated to avoid incrementing multiple times for same scraper
        var updatedScraperIds = new HashSet<int>();

        foreach (var run in staleRuns)
        {
            run.Status = ScraperRunStatus.Failed;
            run.EndTime = DateTime.UtcNow;
            run.ErrorMessage = $"Automatically marked as failed: Run exceeded stale threshold of {staleThreshold.TotalHours:F1} hours with no heartbeat or completion callback.";

            // Update scraper statistics (only once per scraper even if multiple runs are stale)
            if (run.ScraperConfiguration != null && !updatedScraperIds.Contains(run.ScraperConfigurationId))
            {
                run.ScraperConfiguration.FailedRuns++;
                run.ScraperConfiguration.UpdatedAt = DateTime.UtcNow;
                updatedScraperIds.Add(run.ScraperConfigurationId);
            }
        }

        if (staleRuns.Any())
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return staleRuns.Count;
    }

    public async Task<List<ScraperRun>> GetRecentByScraperAsync(int scraperId, int count, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperConfigurationId == scraperId)
            .OrderByDescending(r => r.StartTime)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRunStatsProjection>> GetRunStatsProjectionAsync(int scraperId, DateTime cutoffDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(r => r.ScraperConfigurationId == scraperId && r.StartTime >= cutoffDate)
            .OrderByDescending(r => r.StartTime)
            .Select(r => new ScraperRunStatsProjection
            {
                StartTime = r.StartTime,
                EndTime = r.EndTime,
                Status = r.Status,
                ItemsAdded = r.ItemsAdded,
                ItemsUpdated = r.ItemsUpdated
            })
            .ToListAsync(cancellationToken);
    }
}
