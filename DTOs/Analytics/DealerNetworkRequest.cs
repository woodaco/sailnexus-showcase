namespace SailNexus.DTOs.Analytics;

public class DealerNetworkRequest
{
    public List<string> Competitors { get; set; } = new();
    public string Region { get; set; } = string.Empty;
    public int DaysPeriod { get; set; } = 30;
}

public class DealerNetworkAnalysisResponse
{
    public DealerTrends DealerTrends { get; set; } = new();
    public PrivateSellerTrends PrivateSellerTrends { get; set; } = new();
    public List<CompetitorMovement> CompetitorMovements { get; set; } = new();
    public NetworkHealthMetrics NetworkHealth { get; set; } = new();
}

public class DealerTrends
{
    public int TotalDealers { get; set; }
    public int ActiveDealers { get; set; }
    public decimal AverageInventorySize { get; set; }
    public decimal AveragePricing { get; set; }
    public List<DealerMetric> TopDealers { get; set; } = new();
    public string TrendDirection { get; set; } = string.Empty;
}

public class PrivateSellerTrends
{
    public int TotalPrivateSellers { get; set; }
    public int NewSellersLast30Days { get; set; }
    public decimal AveragePricing { get; set; }
    public decimal AverageTimeToSale { get; set; }
    public string PreferredPlatform { get; set; } = string.Empty;
}

public class DealerMetric
{
    public string DealerName { get; set; } = string.Empty;
    public int InventoryCount { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal SalesVelocity { get; set; }
}

public class CompetitorMovement
{
    public string Competitor { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public decimal PriceChange { get; set; }
    public int InventoryChange { get; set; }
    public DateTime DetectedAt { get; set; }
}

public class NetworkHealthMetrics
{
    public decimal OverallHealth { get; set; }
    public decimal MarketLiquidity { get; set; }
    public decimal PriceStability { get; set; }
    public int ActiveListings { get; set; }
    public List<string> HealthIssues { get; set; } = new();
}