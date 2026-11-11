using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing adaptive learning results and rules
/// </summary>
public class AdaptiveLearningRepository : GenericRepository<AdaptiveLearningResult>, IAdaptiveLearningRepository
{
    public AdaptiveLearningRepository(SailboatNexusContext context) : base(context)
    {
    }

    /// <summary>
    /// Get learning results by analysis result ID
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Where(r => r.ScraperRunId == analysisResultId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get learning results by learning value range
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetByLearningValueRangeAsync(decimal minLearningValue, decimal maxLearningValue, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Where(r => r.LearningValue >= minLearningValue && r.LearningValue <= maxLearningValue)
            .OrderByDescending(r => r.LearningValue)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get learning results with performance improvement above threshold
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetByMinPerformanceImprovementAsync(decimal minImprovement, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Where(r => r.PerformanceImprovement >= minImprovement)
            .OrderByDescending(r => r.PerformanceImprovement)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recent learning results
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get learning results by patterns discovered range
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetByPatternsDiscoveredRangeAsync(int minPatterns, int maxPatterns, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Where(r => r.PatternsDiscovered >= minPatterns && r.PatternsDiscovered <= maxPatterns)
            .OrderByDescending(r => r.PatternsDiscovered)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get learning statistics for system performance
    /// </summary>
    public async Task<Dictionary<string, object>> GetLearningStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.AdaptiveLearningResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var stats = new Dictionary<string, object>
        {
            ["totalLearningResults"] = await query.CountAsync(cancellationToken),
            ["averageLearningValue"] = await query.Select(r => r.LearningValue).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["averagePerformanceImprovement"] = await query.Select(r => r.PerformanceImprovement).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["successfulLearning"] = await query.CountAsync(r => r.Success, cancellationToken),
            ["totalRulesCreated"] = await query.SumAsync(r => r.NewRulesCreated, cancellationToken),
            ["totalAdaptationsApplied"] = await query.SumAsync(r => r.AdaptationsApplied, cancellationToken),
            ["totalPatternsDiscovered"] = await query.SumAsync(r => r.PatternsDiscovered, cancellationToken),
            ["totalModelUpdates"] = await query.SumAsync(r => r.ModelUpdates, cancellationToken),
            ["averageProcessingTime"] = await query.Select(r => r.ProcessingTimeMs).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["activeLearningResults"] = await query.CountAsync(r => r.IsActive, cancellationToken),
            ["averageConfidenceScore"] = await query.Select(r => r.ConfidenceScore).DefaultIfEmpty().AverageAsync(cancellationToken)
        };

        return stats;
    }

    /// <summary>
    /// Get performance improvement trends over time
    /// </summary>
    public async Task<List<Dictionary<string, object>>> GetPerformanceImprovementTrendsAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        var results = await _context.AdaptiveLearningResults
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate)
            .GroupBy(r => new { r.CreatedAt.Year, r.CreatedAt.Month, r.CreatedAt.Day })
            .Select(g => new
            {
                Date = new DateTime(g.Key.Year, g.Key.Month, g.Key.Day),
                AverageImprovement = g.Average(r => r.PerformanceImprovement),
                Count = g.Count(),
                MaxImprovement = g.Max(r => r.PerformanceImprovement),
                MinImprovement = g.Min(r => r.PerformanceImprovement)
            })
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

        return results.Select(r => new Dictionary<string, object>
        {
            ["date"] = r.Date,
            ["averageImprovement"] = r.AverageImprovement,
            ["count"] = r.Count,
            ["maxImprovement"] = r.MaxImprovement,
            ["minImprovement"] = r.MinImprovement
        }).ToList();
    }

    /// <summary>
    /// Get learning effectiveness by analysis type
    /// </summary>
    public async Task<Dictionary<string, decimal>> GetLearningEffectivenessByTypeAsync(CancellationToken cancellationToken = default)
    {
        var results = await _context.AdaptiveLearningResults
            .Where(r => r.LearningMode != null)
            .GroupBy(r => r.LearningMode)
            .Select(g => new
            {
                LearningMode = g.Key,
                AverageEffectiveness = g.Average(r => r.LearningValue),
                AverageImprovement = g.Average(r => r.PerformanceImprovement)
            })
            .ToListAsync(cancellationToken);

        return results.ToDictionary(
            x => x.LearningMode ?? "Unknown",
            x => (x.AverageEffectiveness + (decimal)x.AverageImprovement / 100) / 2
        );
    }

    /// <summary>
    /// Search learning results
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> SearchAsync(
        string? searchTerm = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minLearningValue = null,
        decimal? minPerformanceImprovement = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(r => r.AnalysisId.Contains(searchTerm) ||
                                   r.LearningEventId != null && r.LearningEventId.Contains(searchTerm) ||
                                   r.LearningMode != null && r.LearningMode.Contains(searchTerm) ||
                                   r.RuleApplied != null && r.RuleApplied.Contains(searchTerm) ||
                                   r.ImprovementType != null && r.ImprovementType.Contains(searchTerm));
        }

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);
        if (minLearningValue.HasValue)
            query = query.Where(r => r.LearningValue >= minLearningValue.Value);
        if (minPerformanceImprovement.HasValue)
            query = query.Where(r => r.PerformanceImprovement >= minPerformanceImprovement.Value);

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get top learning results by performance improvement
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetTopByPerformanceImprovementAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .OrderByDescending(r => r.PerformanceImprovement)
            .ThenByDescending(r => r.LearningValue)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get learning results with recommendations (simplified - returns results with learning rules)
    /// </summary>
    public async Task<List<AdaptiveLearningResult>> GetWithRecommendationsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Where(r => r.LearningRules.Any())
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    // GenerateLearningRecommendationsAsync was removed — recommendations are
    // now produced by the composable providers under
    // Services/AdaptiveLearning/Providers/Recommendations/ + orchestrated
    // by IAdaptiveLearningRecommendationGenerator. See CLAUDE.md.

    /// <summary>
    /// Delete old learning results beyond retention period
    /// </summary>
    public async Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var oldResults = _context.AdaptiveLearningResults
            .Where(r => r.CreatedAt < cutoffDate && !r.IsActive);

        var count = await oldResults.CountAsync(cancellationToken);
        _context.AdaptiveLearningResults.RemoveRange(oldResults);
        await _context.SaveChangesAsync(cancellationToken);

        return count;
    }
}
