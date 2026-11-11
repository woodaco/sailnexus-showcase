using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperActivityLogRepository : GenericRepository<ScraperActivityLog>, IScraperActivityLogRepository
{
    public ScraperActivityLogRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<List<ScraperActivityLog>> GetByRunIdAsync(int runId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.ScraperRunId == runId)
            .OrderBy(l => l.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<ScraperActivityLog?> GetLatestForRunAsync(int runId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.ScraperRunId == runId)
            .OrderByDescending(l => l.Timestamp)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ScraperActivityLog>> GetByScraperIdAsync(int scraperId, DateTime? since = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Where(l => l.ScraperConfigurationId == scraperId);

        if (since.HasValue)
        {
            query = query.Where(l => l.Timestamp >= since.Value);
        }

        return await query
            .OrderByDescending(l => l.Timestamp)
            .Take(500) // Limit to prevent massive result sets
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperActivityLog>> GetByPhaseAsync(int runId, string phase, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.ScraperRunId == runId && l.Phase == phase)
            .OrderBy(l => l.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<ScraperActivitySummary> GetRunSummaryAsync(int runId, CancellationToken cancellationToken = default)
    {
        var logs = await _dbSet
            .Where(l => l.ScraperRunId == runId)
            .ToListAsync(cancellationToken);

        if (logs.Count == 0)
        {
            return new ScraperActivitySummary { RunId = runId };
        }

        var phaseBreakdown = logs
            .GroupBy(l => l.Phase)
            .ToDictionary(g => g.Key, g => g.Count());

        var lastLog = logs.MaxBy(l => l.Timestamp)!;
        var firstLog = logs.MinBy(l => l.Timestamp)!;

        return new ScraperActivitySummary
        {
            RunId = runId,
            TotalLogEntries = logs.Count,
            FirstActivity = firstLog.Timestamp,
            LastActivity = lastLog.Timestamp,
            TotalDuration = lastLog.Timestamp - firstLog.Timestamp,
            PhaseBreakdown = phaseBreakdown,
            TotalItemsProcessed = lastLog.ItemsProcessed,
            TotalItemsFailed = lastLog.ItemsFailed,
            AverageQualityScore = lastLog.AverageQualityScore,
            TotalPagesLoaded = lastLog.PagesLoaded,
            TotalBytesDownloaded = lastLog.BytesDownloaded,
            TotalErrorsEncountered = lastLog.ErrorsEncountered
        };
    }

    public async Task BulkInsertAsync(IEnumerable<ScraperActivityLog> logs, CancellationToken cancellationToken = default)
    {
        await _dbSet.AddRangeAsync(logs);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> DeleteOldLogsAsync(int keepDays = 30, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-keepDays);

        var oldLogs = await _dbSet
            .Where(l => l.Timestamp < cutoffDate)
            .ToListAsync(cancellationToken);

        if (oldLogs.Any())
        {
            _dbSet.RemoveRange(oldLogs);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return oldLogs.Count;
    }

    public async Task<List<ScraperActivityLog>> GetRecentActivityAsync(int count = 100, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(l => l.ScraperConfiguration)
            .OrderByDescending(l => l.Timestamp)
            .Take(count)
            .ToListAsync(cancellationToken);
    }
}
