using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing semantic analysis results
/// </summary>
public class SemanticAnalysisRepository : GenericRepository<SemanticAnalysisResult>, ISemanticAnalysisRepository
{
    public SemanticAnalysisRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<List<SemanticAnalysisResult>> GetByScraperRunAsync(int scraperRunId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperRunId == scraperRunId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetByScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperId == scraperId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<SemanticAnalysisResult?> GetByAnalysisIdAsync(string analysisId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.AnalysisId == analysisId, cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> SearchAsync(
        string? searchTerm = null,
        List<SemanticAnalysisType>? analysisTypes = null,
        List<int>? scraperIds = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool? successOnly = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(r => r.AnalysisId.Contains(searchTerm) ||
                                   r.InsightsSummary!.Contains(searchTerm) ||
                                   r.ComponentsUsed.Contains(searchTerm));
        }

        if (analysisTypes?.Any() == true)
        {
            query = query.Where(r => analysisTypes.Contains(r.AnalysisType));
        }

        if (scraperIds?.Any() == true)
        {
            query = query.Where(r => r.ScraperId.HasValue && scraperIds.Contains(r.ScraperId.Value));
        }

        if (fromDate.HasValue)
        {
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(r => r.CreatedAt <= toDate.Value);
        }

        if (successOnly.HasValue)
        {
            query = query.Where(r => r.Success == successOnly.Value);
        }

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetBySuccessStatusAsync(bool success, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.Success == success)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetByAnalysisTypeAsync(SemanticAnalysisType analysisType, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.AnalysisType == analysisType)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetByMinConfidenceAsync(decimal minConfidence, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ConfidenceScore >= minConfidence)
            .OrderByDescending(r => r.ConfidenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemanticAnalysisResult>> GetByDateRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, object>> GetAnalysisStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticAnalysisResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var stats = await query
            .GroupBy(r => 1)
            .Select(g => new
            {
                TotalAnalyses = g.Count(),
                SuccessfulAnalyses = g.Count(r => r.Success),
                AverageConfidenceScore = g.Average(r => r.ConfidenceScore),
                AverageProcessingTime = g.Average(r => r.ProcessingTimeMs),
                TotalProcessingTime = g.Sum(r => r.ProcessingTimeMs)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new Dictionary<string, object>
        {
            ["totalAnalyses"] = stats?.TotalAnalyses ?? 0,
            ["successfulAnalyses"] = stats?.SuccessfulAnalyses ?? 0,
            ["successRate"] = stats?.TotalAnalyses > 0 ? (decimal)stats.SuccessfulAnalyses / stats.TotalAnalyses : 0,
            ["averageConfidenceScore"] = stats?.AverageConfidenceScore ?? 0,
            ["averageProcessingTimeMs"] = stats?.AverageProcessingTime ?? 0,
            ["totalProcessingTimeMs"] = stats?.TotalProcessingTime ?? 0
        };
    }

    public async Task<Dictionary<string, int>> GetAnalysisTypeBreakdownAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticAnalysisResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var breakdown = await query
            .GroupBy(r => r.AnalysisType)
            .Select(g => new { AnalysisType = g.Key.ToString(), Count = g.Count() })
            .ToDictionaryAsync(x => x.AnalysisType, x => x.Count, cancellationToken);

        return breakdown;
    }

    public async Task<Dictionary<string, decimal>> GetSuccessRatesByAnalysisTypeAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticAnalysisResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var successRates = await query
            .GroupBy(r => r.AnalysisType)
            .Select(g => new
            {
                AnalysisType = g.Key.ToString(),
                SuccessRate = (decimal)g.Count(r => r.Success) / g.Count()
            })
            .ToDictionaryAsync(x => x.AnalysisType, x => x.SuccessRate, cancellationToken);

        return successRates;
    }

    public async Task<List<Dictionary<string, object>>> GetPerformanceTrendsAsync(DateTime fromDate, DateTime toDate, string groupBy = "day", CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate);

        IQueryable<IGrouping<DateTime, SemanticAnalysisResult>> groupedQuery = groupBy.ToLower() switch
        {
            "hour" => query.GroupBy(r => new DateTime(r.CreatedAt.Year, r.CreatedAt.Month, r.CreatedAt.Day, r.CreatedAt.Hour, 0, 0)),
            "day" => query.GroupBy(r => r.CreatedAt.Date),
            "week" => query.GroupBy(r => r.CreatedAt.Date.AddDays(-(int)r.CreatedAt.DayOfWeek)),
            "month" => query.GroupBy(r => new DateTime(r.CreatedAt.Year, r.CreatedAt.Month, 1)),
            _ => query.GroupBy(r => r.CreatedAt.Date)
        };

        var results = await groupedQuery
            .Select(g => new
            {
                Date = g.Key,
                TotalAnalyses = g.Count(),
                SuccessfulAnalyses = g.Count(r => r.Success),
                AverageConfidence = g.Average(r => r.ConfidenceScore),
                AverageProcessingTime = g.Average(r => r.ProcessingTimeMs)
            })
            .ToListAsync(cancellationToken);

        return results.Select(r => new Dictionary<string, object>
        {
            ["date"] = r.Date,
            ["totalAnalyses"] = r.TotalAnalyses,
            ["successfulAnalyses"] = r.SuccessfulAnalyses,
            ["averageConfidence"] = r.AverageConfidence,
            ["averageProcessingTime"] = r.AverageProcessingTime
        }).ToList();
    }

    public async Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var oldResults = await _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt < cutoffDate)
            .ToListAsync(cancellationToken);

        _context.SemanticAnalysisResults.RemoveRange(oldResults);
        await _context.SaveChangesAsync(cancellationToken);

        return oldResults.Count;
    }

    public async Task<List<SemanticAnalysisResult>> GetRunningAnalysesAsync(CancellationToken cancellationToken = default)
    {
        // For this implementation, we'll consider analyses as "running" if they were created recently
        // and don't have completion metadata. In a real system, you'd track running state differently.
        var recentTime = DateTime.UtcNow.AddMinutes(-30); // Consider recent analyses as potentially running

        return await _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.CreatedAt >= recentTime &&
                       (r.ProcessingTimeMs == 0 || !r.Success))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> UpdateAnalysisProgressAsync(string analysisId, Dictionary<string, object> progress, CancellationToken cancellationToken = default)
    {
        var analysis = await _context.SemanticAnalysisResults
            .FirstOrDefaultAsync(r => r.AnalysisId == analysisId, cancellationToken);

        if (analysis == null)
            return false;

        // Store progress in ResultData as JSON since Metadata navigation property no longer exists
        var existingData = string.IsNullOrEmpty(analysis.ResultData)
            ? new Dictionary<string, object>()
            : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(analysis.ResultData) ?? new Dictionary<string, object>();

        // Add progress items to the result data
        foreach (var progressItem in progress)
        {
            existingData[$"progress_{progressItem.Key}"] = progressItem.Value?.ToString() ?? "";
        }

        existingData["lastUpdated"] = DateTime.UtcNow.ToString("O");

        analysis.ResultData = System.Text.Json.JsonSerializer.Serialize(existingData);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task PromoteToActiveAnalysisAsync(int analysisResultId, CancellationToken cancellationToken = default)
    {
        // SqlServerRetryingExecutionStrategy refuses user-initiated transactions
        // unless they're wrapped in CreateExecutionStrategy().ExecuteAsync — see
        // https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#execution-strategies-and-transactions
        // Pre-existing PromoteToActiveAnalysisAsync was throwing on every
        // recluster in dev once the retrying strategy was configured; the
        // catch in ScraperSemanticCallbackService.ProcessSemanticClustersFromDtoAsync was silently swallowing it
        // as "non-clustering type", leaving IsActiveAnalysis=false and the
        // cluster admin overview empty even when 44 clusters were persisted.
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync(cancellationToken);

            var newRow = await _context.SemanticAnalysisResults
                .FirstOrDefaultAsync(r => r.Id == analysisResultId, cancellationToken);
            if (newRow is null)
            {
                throw new InvalidOperationException(
                    $"PromoteToActiveAnalysisAsync: SemanticAnalysisResult id={analysisResultId} not found.");
            }
            if (newRow.AnalysisType != SemanticAnalysisType.Clustering)
            {
                throw new InvalidOperationException(
                    $"PromoteToActiveAnalysisAsync: row {analysisResultId} is {newRow.AnalysisType}, not Clustering.");
            }

            // 1) Demote any currently-active clustering analysis (typically 0 or 1 row).
            var demotedIds = await _context.SemanticAnalysisResults
                .Where(r => r.IsActiveAnalysis
                    && r.AnalysisType == SemanticAnalysisType.Clustering
                    && r.Id != analysisResultId)
                .Select(r => r.Id)
                .ToListAsync(cancellationToken);

            if (demotedIds.Count > 0)
            {
                await _context.SemanticAnalysisResults
                    .Where(r => demotedIds.Contains(r.Id))
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(r => r.IsActiveAnalysis, false),
                        cancellationToken);

                // 2) Flip IsPrimary off on the items that belonged to the demoted runs.
                await _context.SemanticClusterItems
                    .Where(i => i.IsPrimary
                        && i.SemanticCluster != null
                        && demotedIds.Contains(i.SemanticCluster.SemanticAnalysisResultId))
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(i => i.IsPrimary, false),
                        cancellationToken);
            }

            // 3) Promote the new analysis row.
            newRow.IsActiveAnalysis = true;
            await _context.SaveChangesAsync(cancellationToken);

            // 4) Flip IsPrimary on for the items belonging to the new analysis.
            //    A boat can show up multiple times in one analysis if cluster
            //    membership overlaps (it normally doesn't). We pick the highest
            //    similarity per boat to honor the "at most one primary per boat"
            //    invariant maintained by the filtered index.
            var newItems = await _context.SemanticClusterItems
                .Where(i => i.SemanticCluster != null
                    && i.SemanticCluster.SemanticAnalysisResultId == analysisResultId
                    && i.BoatListingId != null)
                .OrderByDescending(i => i.SimilarityScore)
                .ToListAsync(cancellationToken);

            var seenBoats = new HashSet<int>();
            var primaryIds = new List<int>();
            foreach (var item in newItems)
            {
                if (item.BoatListingId is int boatId && seenBoats.Add(boatId))
                {
                    primaryIds.Add(item.Id);
                }
            }
            if (primaryIds.Count > 0)
            {
                await _context.SemanticClusterItems
                    .Where(i => primaryIds.Contains(i.Id))
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(i => i.IsPrimary, true),
                        cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
        });
    }
}
