using SailNexus.DTOs.Semantic;
using SailNexus.Models.Enums;

namespace SailNexus.DTOs.Analytics;

public class MarketTrendsDto
{
    public string Period { get; set; } = string.Empty;
    public decimal AveragePrice { get; set; }
    public decimal PriceChange { get; set; }
    public int TotalListings { get; set; }
    public int SoldListings { get; set; }
    public Dictionary<string, decimal> PriceByCategory { get; set; } = new();
    public List<TrendDataPoint> TrendData { get; set; } = new();
}

public class TrendDataPoint
{
    public DateTime Date { get; set; }
    public decimal Value { get; set; }
    public string Category { get; set; } = string.Empty;
}

public enum PredictionStatus
{
    Ok,
    InsufficientData
}

/// <summary>
/// Which tier of the three-tier cascade produced a given price prediction.
/// </summary>
public enum PricePredictionSource
{
    Heuristic = 0,
    PythonMl = 1,
    ModelPersisted = 2,
}

public class ComparableListingDto
{
    public int ListingId { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public decimal? LengthFt { get; set; }
    public string? Location { get; set; }
    public DateTime LastUpdatedDate { get; set; }
}

public class PricePredictionDto
{
    public PredictionStatus Status { get; set; } = PredictionStatus.Ok;
    public string? StatusReason { get; set; }
    public decimal? PredictedPrice { get; set; }
    public decimal? ConfidenceScore { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public List<string> Factors { get; set; } = new();
    public string TimeHorizon { get; set; } = string.Empty;

    /// <summary>Which cascade tier produced this prediction.</summary>
    public PricePredictionSource Source { get; set; } = PricePredictionSource.Heuristic;

    /// <summary>Model R² on the held-out test set (Python ML tier only).</summary>
    public double? RSquared { get; set; }

    /// <summary>Model artifact version string (Python ML tier only).</summary>
    public string? ModelVersion { get; set; }

    /// <summary>Comparable listings used to anchor the prediction (heuristic tier).</summary>
    public List<ComparableListingDto>? Comparables { get; set; }
}

public class PricePredictionRequest
{
    /// <summary>
    /// Existing-listing prediction path. When > 0, the manager loads this
    /// listing and feeds the full feature set (length, year, location, etc.)
    /// to the model cascade.
    /// </summary>
    public int BoatListingId { get; set; }

    public string TimeHorizon { get; set; } = "6months";
    public Dictionary<string, object> Factors { get; set; } = new();

    /// <summary>
    /// Spec-based prediction path (Fair-Price Calculator). When
    /// <see cref="BoatListingId"/> is 0, the manager builds a synthetic
    /// listing from these fields and runs the heuristic tier directly.
    /// </summary>
    public string? Make { get; set; }
    public string? Model { get; set; }

    /// <summary>Length overall in feet (matches the frontend form field).</summary>
    public decimal? LengthFeet { get; set; }

    public int? Year { get; set; }
}

public class DemandAnalysisDto
{
    public string Category { get; set; } = string.Empty;
    public decimal DemandScore { get; set; }
    public int ActiveListings { get; set; }
    public int RecentSales { get; set; }
    public decimal AverageTimeToSell { get; set; }
    public string MarketTrend { get; set; } = string.Empty;
}

public class DemandAnalysisRequest
{
    public string? Category { get; set; }
    public string? Location { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int Days { get; set; } = 30;
}

public class CompetitiveAnalysisRequest
{
    public string? Category { get; set; }
    public string? Location { get; set; }
    public string? Make { get; set; }
    public decimal? PriceRange { get; set; }
    public int TopCompetitors { get; set; } = 10;
}

public class InventoryAnalysisDto
{
    public string Location { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public int TotalInventory { get; set; }
    public int NewListings { get; set; }
    public int SoldListings { get; set; }
    public decimal AveragePrice { get; set; }
    public int AverageDaysOnMarket { get; set; }
    public string TurnoverRate { get; set; } = string.Empty;
    public decimal InventoryTurnover { get; set; }
    public Dictionary<string, int> CategoryBreakdown { get; set; } = new();
    public List<string> TrendInsights { get; set; } = new();
    public List<InventoryTrendPoint> Trends { get; set; } = new();
}

public class InventoryTrendPoint
{
    public DateTime Date { get; set; }
    public int Count { get; set; }
    public decimal AvgPrice { get; set; }
}

public class SeasonalPatternsDto
{
    public string Season { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal PriceMultiplier { get; set; }
    public decimal DemandIndex { get; set; }
    public int TypicalListings { get; set; }
    public List<string> SeasonalTrends { get; set; } = new();
    public Dictionary<string, SeasonalMetrics> MonthlyPatterns { get; set; } = new();
    public List<SeasonalTrend> YearlyTrends { get; set; } = new();
    public List<string> BestSellingMonths { get; set; } = new();
    public string PeakDemandPeriod { get; set; } = string.Empty;
}

public class SeasonalMetrics
{
    public decimal AveragePrice { get; set; }
    public int ListingCount { get; set; }
    public decimal DemandScore { get; set; }
    public string TrendDirection { get; set; } = string.Empty;
    public decimal AverageDaysToSell { get; set; }
    public decimal PriceVsAverage { get; set; }
    public decimal VolumeVsAverage { get; set; }
}

public class SeasonalTrend
{
    public int Year { get; set; }
    public string Season { get; set; } = string.Empty;
    public decimal AveragePrice { get; set; }
    public int Volume { get; set; }
    public string TrendDirection { get; set; } = string.Empty;
}

public class MarketOpportunityDto
{
    public string OpportunityType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal PotentialValue { get; set; }
    public decimal RiskScore { get; set; }
    public List<string> ActionItems { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public string Timeframe { get; set; } = string.Empty;
}

public class MarketOpportunityRequest
{
    public string? Category { get; set; }
    public string? Location { get; set; }
    public decimal? BudgetRange { get; set; }
    public decimal? Budget { get; set; }
    public string InvestmentType { get; set; } = "any";
}

public class MarketSentimentDto
{
    public decimal SentimentScore { get; set; }
    public string SentimentLabel { get; set; } = string.Empty;
    public Dictionary<string, decimal> CategorySentiment { get; set; } = new();
    public List<string> KeyFactors { get; set; } = new();
    public DateTime LastUpdated { get; set; }
    public List<SentimentTrend> Trends { get; set; } = new();
}

public class MarketDashboardDto
{
    public MarketTrendsDto CurrentTrends { get; set; } = new();
    public MarketSentimentDto Sentiment { get; set; } = new();
    public InventoryAnalysisDto Inventory { get; set; } = new();
    public List<MarketOpportunityDto> TopOpportunities { get; set; } = new();
    public Dictionary<string, object> KeyMetrics { get; set; } = new();
    public AnalyticsMarketOverview Overview { get; set; } = new();
    public List<MarketSegmentDto> TopSegments { get; set; } = new();
    public List<TrendDataPoint> RecentTrends { get; set; } = new();
    public MarketSentimentDto CurrentSentiment { get; set; } = new();
}

public class SentimentTrend
{
    public DateTime Date { get; set; }
    public decimal Score { get; set; }
    public string Label { get; set; } = string.Empty;
}

public class AnalyticsMarketOverview
{
    public int TotalListings { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal MarketCapitalization { get; set; }
    public decimal MonthOverMonthGrowth { get; set; }
    public int ActiveDealers { get; set; }
    public string OverallTrend { get; set; } = string.Empty;
}

public class MarketReportExportRequest
{
    public string ReportType { get; set; } = string.Empty;
    public ExportFormat Format { get; set; } = ExportFormat.Pdf;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public List<string> IncludedSections { get; set; } = new();
}
