using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class AdaptiveLearningResultService : IAdaptiveLearningResultService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AdaptiveLearningResultService> _logger;

    public AdaptiveLearningResultService(SailboatNexusContext context, ILogger<AdaptiveLearningResultService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<AdaptiveLearningResultDto?> GetLearningResultAsync(int id)
    {
        var result = await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == id);

        return result == null ? null : SemanticDtoMappers.MapToLearningResultDto(result, _logger);
    }

    public async Task<List<AdaptiveLearningResultDto>> GetLearningResultsByRunAsync(int scraperRunId)
    {
        var results = await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperRunId == scraperRunId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return results.Select(r => SemanticDtoMappers.MapToLearningResultDto(r, _logger)).ToList();
    }

    public async Task<List<AdaptiveLearningResultDto>> GetLearningResultsByScraperAsync(int scraperId, int limit = 50)
    {
        var results = await _context.AdaptiveLearningResults
            .Include(r => r.LearningRules)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperId == scraperId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync();

        return results.Select(r => SemanticDtoMappers.MapToLearningResultDto(r, _logger)).ToList();
    }

    public async Task<AdaptiveLearningResultDto> CreateLearningResultAsync(AdaptiveLearningResult result)
    {
        _context.AdaptiveLearningResults.Add(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created learning result {AnalysisId} with {RuleCount} rules and {LearningValue} learning value for scraper run {RunId}",
            result.AnalysisId, result.NewRulesCreated, result.LearningValue, result.ScraperRunId);

        return SemanticDtoMappers.MapToLearningResultDto(result, _logger);
    }

    public async Task<bool> UpdateLearningResultAsync(int id, AdaptiveLearningResult result)
    {
        var existing = await _context.AdaptiveLearningResults.FindAsync(id);
        if (existing == null) return false;

        existing.LearningValue = result.LearningValue;
        existing.PerformanceImprovement = result.PerformanceImprovement;
        existing.IsActive = result.IsActive;
        existing.ExpiresAt = result.ExpiresAt;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteLearningResultAsync(int id)
    {
        var result = await _context.AdaptiveLearningResults.FindAsync(id);
        if (result == null) return false;

        _context.AdaptiveLearningResults.Remove(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted learning result {Id}", id);
        return true;
    }

    public async Task<LearningSystemStatisticsDto> GetLearningSystemStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var learningQuery = _context.AdaptiveLearningResults.AsQueryable();
        var rulesQuery = _context.AdaptiveLearningRules.AsQueryable();

        if (fromDate.HasValue)
        {
            learningQuery = learningQuery.Where(r => r.CreatedAt >= fromDate.Value);
            rulesQuery = rulesQuery.Where(r => r.CreatedAt >= fromDate.Value);
        }
        if (toDate.HasValue)
        {
            learningQuery = learningQuery.Where(r => r.CreatedAt <= toDate.Value);
            rulesQuery = rulesQuery.Where(r => r.CreatedAt <= toDate.Value);
        }

        var stats = new LearningSystemStatisticsDto
        {
            TotalLearningEvents = await learningQuery.CountAsync(),
            ActiveRules = await rulesQuery.CountAsync(r => r.IsActive),
            InactiveRules = await rulesQuery.CountAsync(r => !r.IsActive),
            AverageLearningValue = await learningQuery.Select(r => (decimal?)r.LearningValue).AverageAsync() ?? 0m,
            AveragePerformanceImprovement = await learningQuery.Select(r => (decimal?)r.PerformanceImprovement).AverageAsync() ?? 0m,
            TotalAdaptationsApplied = await learningQuery.Select(r => (int?)r.AdaptationsApplied).SumAsync() ?? 0,
            TotalPatternsDiscovered = await learningQuery.Select(r => (int?)r.PatternsDiscovered).SumAsync() ?? 0
        };

        return stats;
    }
}
