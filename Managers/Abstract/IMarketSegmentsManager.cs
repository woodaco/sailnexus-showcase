using SemanticDto = SailNexus.DTOs.Semantic;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Market segment aggregation (count / avg price / trend direction by boat type).
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>GET /api/market/segments</c>. The dashboard composes this manager too.
/// </summary>
public interface IMarketSegmentsManager
{
    Task<List<SemanticDto.MarketSegmentDto>> GetMarketSegmentsAsync(bool includeMetrics = true, CancellationToken cancellationToken = default);
}
