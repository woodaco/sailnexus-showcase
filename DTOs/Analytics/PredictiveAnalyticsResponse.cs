using SailNexus.Models.Enums;

namespace SailNexus.DTOs.Analytics;

public class PredictiveAnalyticsResponse
{
    public PriceMovementPrediction PriceMovement { get; set; } = new();
    public MarketDirectionForecast MarketDirection { get; set; } = new();
    public OptimalPricingRecommendation? OptimalPricing { get; set; }
    public InvestmentRiskAssessment InvestmentRisk { get; set; } = new();
    public TimeToSalePrediction TimeToSale { get; set; } = new();
    public MarketCorrectionForecast MarketCorrection { get; set; } = new();
    public BuyerDemandForecast BuyerDemand { get; set; } = new();
    public SeasonalDemandForecast SeasonalForecasting { get; set; } = new();
}

public class PriceMovementPrediction
{
    public decimal PredictedPrice { get; set; }
    public decimal ConfidenceScore { get; set; }
    public decimal PercentageChange { get; set; }
    public string Direction { get; set; } = string.Empty;
    public List<string> InfluencingFactors { get; set; } = new();
}

public class MarketDirectionForecast
{
    public string Trend { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public string TimeFrame { get; set; } = string.Empty;
    public List<MarketIndicator> Indicators { get; set; } = new();
}

public class MarketIndicator
{
    public string Name { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string Signal { get; set; } = string.Empty;
}

public class OptimalPricingRecommendation
{
    public decimal RecommendedPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public string Strategy { get; set; } = string.Empty;
    public decimal ExpectedDaysToSale { get; set; }
}


public class TimeToSalePrediction
{
    public int EstimatedDays { get; set; }
    public int MinDays { get; set; }
    public int MaxDays { get; set; }
    public decimal Confidence { get; set; }
}

public class MarketCorrectionForecast
{
    public bool CorrectionExpected { get; set; }
    public decimal Probability { get; set; }
    public string Timeframe { get; set; } = string.Empty;
    public decimal EstimatedImpact { get; set; }
}

public class BuyerDemandForecast
{
    public string DemandLevel { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public List<string> PeakPeriods { get; set; } = new();
    public int ActiveBuyersEstimate { get; set; }
}

public class SeasonalDemandForecast
{
    public Season CurrentSeason { get; set; }
    public string SeasonalTrend { get; set; } = string.Empty;
    public decimal SeasonalMultiplier { get; set; }
    public string BestSellingMonth { get; set; } = string.Empty;
}