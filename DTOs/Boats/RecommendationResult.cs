using SailNexus.DTOs.Market;

namespace SailNexus.DTOs.Boats;

public class RecommendationResult
{
    public List<BoatRecommendationDto> Recommendations { get; set; } = new();
    public RecommendationInsights Insights { get; set; } = new();
    public List<AlternativeOption> Alternatives { get; set; } = new();
    public MarketContext MarketContext { get; set; } = new();
    public PersonalizationScore PersonalizationScore { get; set; } = new();
}