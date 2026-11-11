// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns the multi-factor deal-quality score: price /
// condition / market / location / timing, combined with the SWOT narrative
// and prescriptive action items.

using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IDealQualityAnalyzer
{
    Task<DealQualityScore> AnalyzeDealQualityAsync(
        int boatId,
        UserPreferences preferences,
        CancellationToken cancellationToken = default);
}
