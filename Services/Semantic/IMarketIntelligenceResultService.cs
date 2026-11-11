using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Persistence surface for <see cref="MarketIntelligenceResult"/> rows —
/// the analysis-level container. Sister narrow interface
/// <see cref="IMarketSegmentService"/> owns the per-segment read paths
/// on <see cref="MarketSegmentResult"/>.
/// </summary>
public interface IMarketIntelligenceResultService
{
    Task<MarketIntelligenceResultDto?> GetMarketIntelligenceResultAsync(int id);
    Task<List<MarketIntelligenceResultDto>> GetMarketIntelligenceByRunAsync(int scraperRunId);
    Task<List<MarketIntelligenceResultDto>> GetMarketIntelligenceByScraperAsync(int scraperId, int limit = 50);
    Task<List<MarketIntelligenceResultDto>> GetAllMarketIntelligenceResultsAsync();
    Task<MarketIntelligenceResultDto> CreateMarketIntelligenceResultAsync(MarketIntelligenceResult result);
    Task<bool> UpdateMarketIntelligenceResultAsync(int id, MarketIntelligenceResult result);
    Task<bool> DeleteMarketIntelligenceResultAsync(int id);
}
