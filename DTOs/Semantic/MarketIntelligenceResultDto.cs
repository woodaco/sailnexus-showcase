namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for market intelligence analysis results
/// </summary>
public class MarketIntelligenceResultDto
{
    public int Id { get; set; }
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public string AnalysisId { get; set; } = "";
    public string AnalysisScope { get; set; } = "";
    public string? MarketOverview { get; set; }
    public decimal ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
    public int DataPointsAnalyzed { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Price analysis results
    /// </summary>
    public MarketPriceAnalysisDto? PriceAnalysis { get; set; }

    /// <summary>
    /// Market segments analysis
    /// </summary>
    public List<MarketSegmentDto> MarketSegments { get; set; } = new();

    /// <summary>
    /// Trend analysis results
    /// </summary>
    public MarketTrendAnalysisDto? TrendAnalysis { get; set; }

    public CompetitiveLandscapeDto? CompetitiveLandscape { get; set; }

    public List<InvestmentOpportunityDto> InvestmentOpportunities { get; set; } = new();

    public MarketPredictionsDto? MarketPredictions { get; set; }

    public RiskAssessmentDto? RiskAssessment { get; set; }

    public List<BusinessInsightDto> BusinessInsights { get; set; } = new();
}


public class MarketPriceAnalysisDto
{
    public decimal? AveragePrice { get; set; }
    public decimal? MedianPrice { get; set; }
    public decimal? PriceMin { get; set; }
    public decimal? PriceMax { get; set; }
    public decimal? PriceVolatility { get; set; }
    public List<PriceBucketDto> PriceDistribution { get; set; } = new();
    public List<PriceTrendDto> PriceTrends { get; set; } = new();
}

/// <summary>
/// DTO for price buckets in price analysis
/// </summary>
public class PriceBucketDto
{
    public decimal RangeMin { get; set; }
    public decimal RangeMax { get; set; }
    public int Count { get; set; }
    public decimal Percentage { get; set; }
}

/// <summary>
/// DTO for price trends
/// </summary>
public class PriceTrendDto
{
    public DateTime Date { get; set; }
    public decimal AveragePrice { get; set; }
    public int ListingCount { get; set; }
    public decimal? ChangePercentage { get; set; }
}

public class MarketTrendAnalysisDto
{
    public string OverallTrend { get; set; } = "";
    public decimal? TrendStrength { get; set; }
    public List<TrendInsightDto> TrendInsights { get; set; } = new();
    public List<SeasonalPatternDto> SeasonalPatterns { get; set; } = new();
}

/// <summary>
/// DTO for trend insights
/// </summary>
public class TrendInsightDto
{
    public string Category { get; set; } = "";
    public string Insight { get; set; } = "";
    public decimal Confidence { get; set; }
    public string Impact { get; set; } = "";
}

/// <summary>
/// DTO for seasonal patterns
/// </summary>
public class SeasonalPatternDto
{
    public string Season { get; set; } = "";
    public decimal DemandMultiplier { get; set; }
    public string Description { get; set; } = "";
}

public class CompetitiveLandscapeDto
{
    public int CompetitorCount { get; set; }
    public string CompetitiveIntensity { get; set; } = "";
    public List<CompetitorDto> TopCompetitors { get; set; } = new();
    public List<string> CompetitiveAdvantages { get; set; } = new();
    public List<string> MarketGaps { get; set; } = new();
}

public class CompetitorDto
{
    public string Name { get; set; } = "";
    public decimal MarketShare { get; set; }
    public int ListingCount { get; set; }
    public decimal? AveragePrice { get; set; }
    public string? Strengths { get; set; }
    public string? Weaknesses { get; set; }
}

/// <summary>
/// DTO for investment opportunities
/// </summary>
public class InvestmentOpportunityDto
{
    public string OpportunityType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal PotentialReturn { get; set; }
    public string RiskLevel { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public List<string> RequiredActions { get; set; } = new();
}

public class MarketPredictionsDto
{
    public string TimeHorizon { get; set; } = "";
    public List<PredictionDto> Predictions { get; set; } = new();
    public decimal? OverallConfidence { get; set; }
    public List<string> KeyAssumptions { get; set; } = new();
}

/// <summary>
/// DTO for individual predictions
/// </summary>
public class PredictionDto
{
    public string Category { get; set; } = "";
    public string Prediction { get; set; } = "";
    public decimal Confidence { get; set; }
    public string Impact { get; set; } = "";
    public DateTime? Timeline { get; set; }
}

public class RiskAssessmentDto
{
    public string OverallRiskLevel { get; set; } = "";
    public decimal? RiskScore { get; set; }
    public List<RiskFactorDto> RiskFactors { get; set; } = new();
    public List<string> MitigationStrategies { get; set; } = new();
}

/// <summary>
/// DTO for risk factors
/// </summary>
public class RiskFactorDto
{
    public string RiskType { get; set; } = "";
    public string Description { get; set; } = "";
    public string Severity { get; set; } = "";
    public decimal Probability { get; set; }
    public string? Mitigation { get; set; }
}

/// <summary>
/// DTO for business insights
/// </summary>
public class BusinessInsightDto
{
    public string Category { get; set; } = "";
    public string Insight { get; set; } = "";
    public string Impact { get; set; } = "";
    public decimal Confidence { get; set; }
    public List<string> ActionItems { get; set; } = new();
}

public class MarketSegmentDto
{
    public int Id { get; set; }
    public string SegmentName { get; set; } = "";
    public string SegmentType { get; set; } = "";
    public string? Description { get; set; }
    public int MarketSize { get; set; }
    public decimal MarketSharePercentage { get; set; }
    public decimal? AveragePrice { get; set; }
    public decimal? PriceRangeMin { get; set; }
    public decimal? PriceRangeMax { get; set; }
    public decimal? GrowthRate { get; set; }
    public string? DemandLevel { get; set; }
    public string? SupplyLevel { get; set; }
    public string? CompetitiveIntensity { get; set; }
    public List<string> KeyCharacteristics { get; set; } = new();
    public List<string> Opportunities { get; set; } = new();
    public List<string> Risks { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public int Count { get; set; }
    public decimal MarketShare { get; set; }
    public string TrendDirection { get; set; } = "";
}