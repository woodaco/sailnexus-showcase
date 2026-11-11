using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Narrow impl of <see cref="IAnalysisResultService"/>. T-0688 carve-out
/// from the legacy partial-class <c>SemanticIntelligenceService.Analysis.cs</c>
/// + the un-narrow GetSemanticAnalysisResultsAsync read on
/// <c>SemanticIntelligenceService.Statistics.cs</c>.
/// </summary>
public sealed class AnalysisResultService : IAnalysisResultService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AnalysisResultService> _logger;

    public AnalysisResultService(SailboatNexusContext context, ILogger<AnalysisResultService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<SemanticAnalysisResultDto?> GetAnalysisResultAsync(int id)
    {
        var result = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == id);

        return result == null ? null : SemanticDtoMappers.MapToAnalysisResultDto(result);
    }

    public async Task<List<SemanticAnalysisResultDto>> GetAnalysisResultsByRunAsync(int scraperRunId)
    {
        var results = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperRunId == scraperRunId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToAnalysisResultDto).ToList();
    }

    public async Task<List<SemanticAnalysisResultDto>> GetAnalysisResultsByScraperAsync(int scraperId, int limit = 50)
    {
        var results = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperId == scraperId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToAnalysisResultDto).ToList();
    }

    public async Task<List<SemanticAnalysisResultDto>> GetRecentAnalysisResultsAsync(int limit = 20)
    {
        var results = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToAnalysisResultDto).ToList();
    }

    public async Task<List<SemanticAnalysisResultDto>> GetSemanticAnalysisResultsAsync(int skip = 0, int take = 50)
    {
        var results = await _context.SemanticAnalysisResults
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return results.Select(r => new SemanticAnalysisResultDto
        {
            Id = r.Id,
            ScraperRunId = r.ScraperRunId,
            ScraperId = r.ScraperId,
            AnalysisId = r.AnalysisId,
            AnalysisType = r.AnalysisType.ToString(),
            ProcessingTimeMs = r.ProcessingTimeMs,
            Success = r.Success,
            ErrorMessage = r.ErrorMessage,
            CreatedAt = r.CreatedAt
        }).ToList();
    }

    public async Task<SemanticAnalysisResultDto> CreateAnalysisResultAsync(SemanticAnalysisResult result)
    {
        _context.SemanticAnalysisResults.Add(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created semantic analysis result {AnalysisId} for scraper run {RunId}",
            result.AnalysisId, result.ScraperRunId);

        return SemanticDtoMappers.MapToAnalysisResultDto(result);
    }

    public async Task<bool> UpdateAnalysisResultAsync(int id, SemanticAnalysisResult result)
    {
        var existing = await _context.SemanticAnalysisResults.FindAsync(id);
        if (existing == null) return false;

        existing.ConfidenceScore = result.ConfidenceScore;
        existing.ProcessingTimeMs = result.ProcessingTimeMs;
        existing.ComponentsUsed = result.ComponentsUsed;
        existing.InsightsSummary = result.InsightsSummary;
        existing.Success = result.Success;
        existing.ErrorMessage = result.ErrorMessage;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAnalysisResultAsync(int id)
    {
        var result = await _context.SemanticAnalysisResults.FindAsync(id);
        if (result == null) return false;

        _context.SemanticAnalysisResults.Remove(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted semantic analysis result {Id}", id);
        return true;
    }
}
