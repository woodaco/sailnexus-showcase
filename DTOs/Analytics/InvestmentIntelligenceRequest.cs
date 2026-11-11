namespace SailNexus.DTOs.Analytics;

public class InvestmentIntelligenceRequest
{
    public int YearsLookback { get; set; } = 5;
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public decimal Budget { get; set; }
    public string RiskTolerance { get; set; } = "moderate";
    public List<string> PortfolioAssets { get; set; } = new();
    public string Region { get; set; } = string.Empty;
    public decimal ConfidenceThreshold { get; set; } = 0.8m;
    public int UserId { get; set; }
    public List<string> InterestedBoats { get; set; } = new();
}

public class InvestmentIntelligenceResponse
{
    public List<AppreciatingBoatType> AppreciatingBoatTypes { get; set; } = new();
    public DepreciationAnalysis DepreciationAnalysis { get; set; } = new();
    public List<InvestmentRecommendation> InvestmentRecommendations { get; set; } = new();
    public PortfolioAnalysis PortfolioAnalysis { get; set; } = new();
    public MarketStabilityAssessment MarketStability { get; set; } = new();
    public List<UndervaluedListing> UndervaluedListings { get; set; } = new();
    public OptimalTimingRecommendation OptimalTiming { get; set; } = new();
}

public class AppreciatingBoatType
{
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public decimal AppreciationRate { get; set; }
    public decimal AverageAnnualReturn { get; set; }
    public int SampleSize { get; set; }
}

public class DepreciationAnalysis
{
    public decimal FirstYearDepreciation { get; set; }
    public decimal FiveYearDepreciation { get; set; }
    public decimal TenYearDepreciation { get; set; }
    public string DepreciationCurve { get; set; } = string.Empty;
    public decimal ResaleValueRetention { get; set; }
}

public class InvestmentRecommendation
{
    public int ListingId { get; set; }
    public string BoatDetails { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal ProjectedValue { get; set; }
    public decimal ExpectedReturn { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
}

public class PortfolioAnalysis
{
    public decimal TotalValue { get; set; }
    public decimal ProjectedValue { get; set; }
    public string RiskProfile { get; set; } = string.Empty;
    public List<RiskEvent> PotentialRisks { get; set; } = new();
    public string DiversificationScore { get; set; } = string.Empty;
}

public class RiskEvent
{
    public string Event { get; set; } = string.Empty;
    public decimal Probability { get; set; }
    public decimal PotentialImpact { get; set; }
}

public class MarketStabilityAssessment
{
    public string StabilityLevel { get; set; } = string.Empty;
    public decimal VolatilityIndex { get; set; }
    public List<string> StabilityFactors { get; set; } = new();
    public string Outlook { get; set; } = string.Empty;
}

public class UndervaluedListing
{
    public int ListingId { get; set; }
    public string BoatDetails { get; set; } = string.Empty;
    public decimal CurrentPrice { get; set; }
    public decimal EstimatedValue { get; set; }
    public decimal UndervaluationPercentage { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class OptimalTimingRecommendation
{
    public string Action { get; set; } = string.Empty; // "buy", "sell", "hold"
    public string Timeframe { get; set; } = string.Empty;
    public decimal ConfidenceScore { get; set; }
    public List<string> SupportingFactors { get; set; } = new();
}