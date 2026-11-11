using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class MarketIntelligenceResultService : IMarketIntelligenceResultService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketIntelligenceResultService> _logger;

    public MarketIntelligenceResultService(SailboatNexusContext context, ILogger<MarketIntelligenceResultService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<MarketIntelligenceResultDto?> GetMarketIntelligenceResultAsync(int id)
    {
        var result = await _context.MarketIntelligenceResults
            .Include(r => r.MarketSegments)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == id);

        return result == null ? null : SemanticDtoMappers.MapToMarketIntelligenceDto(result);
    }

    public async Task<List<MarketIntelligenceResultDto>> GetMarketIntelligenceByRunAsync(int scraperRunId)
    {
        var results = await _context.MarketIntelligenceResults
            .Include(r => r.MarketSegments)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperRunId == scraperRunId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToMarketIntelligenceDto).ToList();
    }

    public async Task<List<MarketIntelligenceResultDto>> GetMarketIntelligenceByScraperAsync(int scraperId, int limit = 50)
    {
        var results = await _context.MarketIntelligenceResults
            .Include(r => r.MarketSegments)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperId == scraperId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync();

        return results.Select(SemanticDtoMappers.MapToMarketIntelligenceDto).ToList();
    }

    public async Task<List<MarketIntelligenceResultDto>> GetAllMarketIntelligenceResultsAsync()
    {
        var results = await _context.MarketIntelligenceResults
            .Include(r => r.MarketSegments)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        _logger.LogInformation("Retrieved {Count} market intelligence results from database", results.Count);
        return results.Select(r => new MarketIntelligenceResultDto
        {
            Id = r.Id,
            ScraperRunId = r.ScraperRunId,
            ScraperId = r.ScraperId,
            AnalysisId = r.AnalysisId,
            AnalysisScope = r.AnalysisScope,
            MarketOverview = r.MarketOverview,
            ConfidenceScore = r.ConfidenceScore,
            ProcessingTimeMs = r.ProcessingTimeMs,
            DataPointsAnalyzed = r.DataPointsAnalyzed,
            Success = r.Success,
            ErrorMessage = r.ErrorMessage,
            CreatedAt = r.CreatedAt,
            MarketSegments = r.MarketSegments?.Count > 0 ? new List<MarketSegmentDto>() : new List<MarketSegmentDto>(),
            CompetitiveLandscape = null
        }).ToList();
    }

    public async Task<MarketIntelligenceResultDto> CreateMarketIntelligenceResultAsync(MarketIntelligenceResult result)
    {
        _context.MarketIntelligenceResults.Add(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created market intelligence result {AnalysisId} for scraper run {RunId}",
            result.AnalysisId, result.ScraperRunId);

        return SemanticDtoMappers.MapToMarketIntelligenceDto(result);
    }

    public async Task<bool> UpdateMarketIntelligenceResultAsync(int id, MarketIntelligenceResult result)
    {
        var existing = await _context.MarketIntelligenceResults.FindAsync(id);
        if (existing == null) return false;

        existing.MarketOverview = result.MarketOverview;
        existing.ConfidenceScore = result.ConfidenceScore;
        existing.DataPointsAnalyzed = result.DataPointsAnalyzed;
        existing.Success = result.Success;
        existing.ErrorMessage = result.ErrorMessage;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteMarketIntelligenceResultAsync(int id)
    {
        var result = await _context.MarketIntelligenceResults.FindAsync(id);
        if (result == null) return false;

        _context.MarketIntelligenceResults.Remove(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted market intelligence result {Id}", id);
        return true;
    }
}
