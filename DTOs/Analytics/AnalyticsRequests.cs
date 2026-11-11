using SailNexus.DTOs.Boats;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Analytics;

public class PriceTrendAnalysisRequest
{
    public string? Make { get; set; }

    public string? Model { get; set; }

    public YearRange? YearRange { get; set; }

    public LengthRange? LengthRange { get; set; }

    public PriceRange? PriceRange { get; set; }

    public int TimeFrameMonths { get; set; } = 24;

    public bool IncludeForecast { get; set; } = true;

    public int ForecastMonths { get; set; } = 12;

    public decimal ConfidenceLevel { get; set; } = 0.95m;
}

public class DealQualityAnalysisRequest
{
    public int? BoatListingId { get; set; }

    public string? Make { get; set; }

    public string? Model { get; set; }

    public int? Year { get; set; }

    public decimal CurrentPrice { get; set; }

    public decimal? Length { get; set; }

    public string? Condition { get; set; }

    public string? Location { get; set; }

    public bool IncludePriceComparison { get; set; } = true;

    public bool IncludeMarketPosition { get; set; } = true;

    public bool IncludeInvestmentPotential { get; set; } = true;
}

public class InvestmentAnalysisRequest
{
    public int? BoatListingId { get; set; }

    public decimal PurchasePrice { get; set; }

    public int ExpectedOwnershipYears { get; set; } = 5;

    public decimal? EstimatedMaintenanceCostPerYear { get; set; }

    [JsonPropertyName("expectedUsageType")]
    public InvestmentUsageType UsageType { get; set; } = InvestmentUsageType.Personal;

    public bool IncludeROIProjection { get; set; } = true;

    public bool IncludeDepreciationAnalysis { get; set; } = true;

    public bool IncludeMarketRiskAssessment { get; set; } = true;
}

public enum InvestmentUsageType
{
    Personal,
    Charter,
    FlipInvestment,
    LongTermHold
}