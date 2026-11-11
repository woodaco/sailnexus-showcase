using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Read surface for <c>MarketSegmentResult</c> rows. Carved out of the
/// legacy ISemanticIntelligenceService god-interface during T-0688 so
/// callers that only need segment lookups don't pull in the full
/// <see cref="IMarketIntelligenceResultService"/>.
/// </summary>
public interface IMarketSegmentService
{
    Task<List<MarketSegmentDto>> GetMarketSegmentsAsync(int marketIntelligenceId);
    Task<List<MarketSegmentDto>> GetTopMarketSegmentsAsync(int limit = 10);
    Task<List<MarketSegmentDto>> SearchMarketSegmentsAsync(
        string? searchTerm = null,
        string? segmentType = null,
        decimal? minGrowthRate = null,
        int skip = 0,
        int take = 50);
}
