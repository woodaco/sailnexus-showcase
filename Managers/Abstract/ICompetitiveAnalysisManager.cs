using SailNexus.DTOs.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Source-based competitive analysis (market share, HHI, strategic recommendations).
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>POST /api/market/competitive-analysis</c>.
/// </summary>
public interface ICompetitiveAnalysisManager
{
    Task<SemanticDto.CompetitiveAnalysisDto> GetCompetitiveAnalysisAsync(CompetitiveAnalysisRequest request, CancellationToken cancellationToken = default);
}
