using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class SemanticAnalyticsService : ISemanticAnalyticsService
{
    private readonly SailboatNexusContext _context;

    public SemanticAnalyticsService(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<List<SemanticAnalysisResultDto>> SearchAnalysisResultsAsync(
        string? searchTerm = null,
        List<SemanticAnalysisType>? analysisTypes = null,
        List<int>? scraperIds = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool? successOnly = null,
        int skip = 0,
        int take = 50)
    {
        var query = _context.SemanticAnalysisResults
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(r =>
                r.AnalysisId.Contains(searchTerm) ||
                r.InsightsSummary!.Contains(searchTerm) ||
                r.ComponentsUsed.Contains(searchTerm));
        }

        if (analysisTypes?.Any() == true)
            query = query.Where(r => analysisTypes.Contains(r.AnalysisType));

        if (scraperIds?.Any() == true)
            query = query.Where(r => r.ScraperId.HasValue && scraperIds.Contains(r.ScraperId.Value));

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        if (successOnly.HasValue)
            query = query.Where(r => r.Success == successOnly.Value);

        var results = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToAnalysisResultDto).ToList();
    }

    public async Task<List<SemanticClusterDto>> SearchClustersAsync(
        string? searchTerm = null,
        string? marketCategory = null,
        decimal? minCoherenceScore = null,
        int? minSize = null,
        int skip = 0,
        int take = 50)
    {
        var query = _context.SemanticClusters
            .Include(c => c.Items.OrderByDescending(i => i.SimilarityScore).Take(3))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(c =>
                c.Label.Contains(searchTerm) ||
                c.Description!.Contains(searchTerm) ||
                c.KeyThemes!.Contains(searchTerm));
        }

        if (!string.IsNullOrWhiteSpace(marketCategory))
            query = query.Where(c => c.MarketCategory == marketCategory);

        if (minCoherenceScore.HasValue)
            query = query.Where(c => c.CoherenceScore >= minCoherenceScore.Value);

        if (minSize.HasValue)
            query = query.Where(c => c.Size >= minSize.Value);

        var clusters = await query
            .OrderByDescending(c => c.CoherenceScore)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return clusters.Select(SemanticDtoMappers.MapToClusterDto).ToList();
    }

    public async Task<Dictionary<string, object>> GetAnalyticsDataAsync(DateTime fromDate, DateTime toDate)
    {
        var analytics = new Dictionary<string, object>();

        var analysisCount = await _context.SemanticAnalysisResults
            .CountAsync(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate);

        var successRate = await CalculateSuccessRateAsync(fromDate, toDate);

        var avgProcessingTime = await _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate)
            .Select(r => (decimal?)r.ProcessingTimeMs)
            .AverageAsync() ?? 0m;

        analytics["total_analyses"] = analysisCount;
        analytics["success_rate"] = successRate;
        analytics["avg_processing_time_ms"] = avgProcessingTime;

        return analytics;
    }

    public async Task<List<Dictionary<string, object>>> GetPerformanceTrendsAsync(DateTime fromDate, DateTime toDate, string groupBy = "day")
    {
        var trends = new List<Dictionary<string, object>>();

        var query = _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate);

        switch (groupBy.ToLower())
        {
            case "hour":
                var hourlyStats = await query
                    .GroupBy(r => new
                    {
                        Year = r.CreatedAt.Year,
                        Month = r.CreatedAt.Month,
                        Day = r.CreatedAt.Day,
                        Hour = r.CreatedAt.Hour
                    })
                    .Select(g => new
                    {
                        DateTime = new DateTime(g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, 0, 0),
                        Count = g.Count(),
                        SuccessCount = g.Count(r => r.Success),
                        AvgProcessingTime = g.Average(r => r.ProcessingTimeMs)
                    })
                    .OrderBy(g => g.DateTime)
                    .ToListAsync();

                foreach (var stat in hourlyStats)
                {
                    trends.Add(new Dictionary<string, object>
                    {
                        ["date"] = stat.DateTime,
                        ["total_analyses"] = stat.Count,
                        ["successful_analyses"] = stat.SuccessCount,
                        ["success_rate"] = stat.Count > 0 ? (decimal)stat.SuccessCount / stat.Count * 100 : 0,
                        ["avg_processing_time_ms"] = stat.AvgProcessingTime
                    });
                }
                break;

            case "month":
                var monthlyStats = await query
                    .GroupBy(r => new { r.CreatedAt.Year, r.CreatedAt.Month })
                    .Select(g => new
                    {
                        DateTime = new DateTime(g.Key.Year, g.Key.Month, 1),
                        Count = g.Count(),
                        SuccessCount = g.Count(r => r.Success),
                        AvgProcessingTime = g.Average(r => r.ProcessingTimeMs)
                    })
                    .OrderBy(g => g.DateTime)
                    .ToListAsync();

                foreach (var stat in monthlyStats)
                {
                    trends.Add(new Dictionary<string, object>
                    {
                        ["date"] = stat.DateTime,
                        ["total_analyses"] = stat.Count,
                        ["successful_analyses"] = stat.SuccessCount,
                        ["success_rate"] = stat.Count > 0 ? (decimal)stat.SuccessCount / stat.Count * 100 : 0,
                        ["avg_processing_time_ms"] = stat.AvgProcessingTime
                    });
                }
                break;

            case "day":
            default:
                var dailyStats = await query
                    .GroupBy(r => r.CreatedAt.Date)
                    .Select(g => new
                    {
                        Date = g.Key,
                        Count = g.Count(),
                        SuccessCount = g.Count(r => r.Success),
                        AvgProcessingTime = g.Average(r => r.ProcessingTimeMs)
                    })
                    .OrderBy(g => g.Date)
                    .ToListAsync();

                foreach (var stat in dailyStats)
                {
                    trends.Add(new Dictionary<string, object>
                    {
                        ["date"] = stat.Date,
                        ["total_analyses"] = stat.Count,
                        ["successful_analyses"] = stat.SuccessCount,
                        ["success_rate"] = stat.Count > 0 ? (decimal)stat.SuccessCount / stat.Count * 100 : 0,
                        ["avg_processing_time_ms"] = stat.AvgProcessingTime
                    });
                }
                break;
        }

        return trends;
    }

    public async Task<Dictionary<string, int>> GetAnalysisTypeBreakdownAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var query = _context.SemanticAnalysisResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var breakdown = await query
            .GroupBy(r => r.AnalysisType)
            .ToDictionaryAsync(g => g.Key.ToString(), g => g.Count());

        return breakdown;
    }

    public async Task<Dictionary<string, decimal>> GetSuccessRatesByAnalysisTypeAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var query = _context.SemanticAnalysisResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var rates = await query
            .GroupBy(r => r.AnalysisType)
            .Select(g => new
            {
                AnalysisType = g.Key.ToString(),
                SuccessRate = (decimal)g.Count(r => r.Success) / g.Count() * 100
            })
            .ToDictionaryAsync(r => r.AnalysisType, r => r.SuccessRate);

        return rates;
    }

    private async Task<decimal> CalculateSuccessRateAsync(DateTime fromDate, DateTime? toDate = null)
    {
        var query = _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt >= fromDate);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var total = await query.CountAsync();
        if (total == 0) return 0;

        var successful = await query.CountAsync(r => r.Success);
        return (decimal)successful / total * 100;
    }
}
