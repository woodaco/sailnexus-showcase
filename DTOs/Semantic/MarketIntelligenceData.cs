using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Semantic;

public class MarketIntelligenceData
{
    /// <summary>
    /// High-level market overview
    /// </summary>
    public MarketOverview MarketOverview { get; set; } = new();

    /// <summary>
    /// Detailed price analysis
    /// </summary>
    public MarketPriceAnalysisDto PriceAnalysis { get; set; } = new();

    /// <summary>
    /// Market segment analysis
    /// </summary>
    public List<MarketSegmentDto> SegmentAnalysis { get; set; } = new();

    /// <summary>
    /// Trend analysis and patterns
    /// </summary>
    public MarketTrendAnalysisDto TrendAnalysis { get; set; } = new();

    /// <summary>
    /// Competitive landscape analysis
    /// </summary>
    public CompetitiveLandscapeDto CompetitiveLandscape { get; set; } = new();

    /// <summary>
    /// Investment opportunities identified
    /// </summary>
    public List<InvestmentOpportunityDto> InvestmentOpportunities { get; set; } = new();

    /// <summary>
    /// Market predictions and forecasts
    /// </summary>
    public MarketPredictionsDto MarketPredictions { get; set; } = new();

    /// <summary>
    /// Risk assessment for the market
    /// </summary>
    public RiskAssessmentDto RiskAssessment { get; set; } = new();

    /// <summary>
    /// Actionable business insights
    /// </summary>
    public List<BusinessInsightDto> BusinessInsights { get; set; } = new();
}