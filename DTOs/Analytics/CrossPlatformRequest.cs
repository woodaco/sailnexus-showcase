namespace SailNexus.DTOs.Analytics;

public class CrossPlatformRequest
{
    public List<string> Platforms { get; set; } = new();
    public string? Make { get; set; }
    public string? Model { get; set; }
    public DTOs.Boats.PriceRange? PriceRange { get; set; }
    public int DaysPeriod { get; set; } = 30;
}

public class CrossPlatformAggregationResponse
{
    public PlatformComparison PlatformComparison { get; set; } = new();
    public PricingAnalysis PricingAnalysis { get; set; } = new();
    public InventoryMetrics InventoryMetrics { get; set; } = new();
    public QualityMetrics QualityMetrics { get; set; } = new();
    public ArbitrageOpportunities ArbitrageOpportunities { get; set; } = new();
}

public class PlatformComparison
{
    public List<PlatformMetric> Platforms { get; set; } = new();
    public string BestValuePlatform { get; set; } = string.Empty;
    public string LargestInventoryPlatform { get; set; } = string.Empty;
}

public class PlatformMetric
{
    public string Platform { get; set; } = string.Empty;
    public int ListingCount { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public int NewListingsLast7Days { get; set; }
}

public class PricingAnalysis
{
    public decimal LowestPrice { get; set; }
    public decimal HighestPrice { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal PriceVariance { get; set; }
    public List<PriceTrend> Trends { get; set; } = new();
}

public class PriceTrend
{
    public string Platform { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty;
    public decimal PercentageChange { get; set; }
}

public class InventoryMetrics
{
    public int TotalListings { get; set; }
    public int UniqueListings { get; set; }
    public int DuplicateListings { get; set; }
    public decimal TurnoverRate { get; set; }
}

public class QualityMetrics
{
    public decimal AverageListingQuality { get; set; }
    public int VerifiedDealerListings { get; set; }
    public int PrivateSellerListings { get; set; }
    public decimal PhotoQualityScore { get; set; }
}

public class ArbitrageOpportunities
{
    public List<ArbitrageOpportunity> Opportunities { get; set; } = new();
    public decimal TotalPotentialProfit { get; set; }
}

public class ArbitrageOpportunity
{
    public string SourcePlatform { get; set; } = string.Empty;
    public string TargetPlatform { get; set; } = string.Empty;
    public decimal PriceDifference { get; set; }
    public int ListingId { get; set; }
    public string BoatDetails { get; set; } = string.Empty;
}