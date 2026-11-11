namespace SailNexus.DTOs.Analytics;

public class HistoricalAnalysisRequest
{
    public string? Make { get; set; }
    public string? Model { get; set; }
    public string? Region { get; set; }
    public DateRange? YearRange { get; set; }
    public List<string> Metrics { get; set; } = new() { "price", "volume", "demand" };
}

public class DateRange
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}

public class HistoricalAnalysisResponse
{
    public MarketTrendsData MarketTrends { get; set; } = new();
    public SeasonalPatternsData SeasonalPatterns { get; set; } = new();
    public List<VolumeAnalysisPoint> VolumeAnalysis { get; set; } = new();
    public PriceEvolutionAnalysis PriceEvolution { get; set; } = new();
}

public class MarketTrendsData
{
    public List<TrendPoint> PriceTrends { get; set; } = new();
    public string OverallDirection { get; set; } = string.Empty;
    public decimal TotalChange { get; set; }
    public decimal AnnualizedReturn { get; set; }
}

public class TrendPoint
{
    public DateTime Date { get; set; }
    public decimal Value { get; set; }
    public decimal MovingAverage { get; set; }
}

public class SeasonalPatternsData
{
    public Dictionary<string, decimal> MonthlyMultipliers { get; set; } = new();
    public string BestSellingMonth { get; set; } = string.Empty;
    public string WorstSellingMonth { get; set; } = string.Empty;
    public decimal SeasonalityStrength { get; set; }
}

public class PriceEvolutionAnalysis
{
    public decimal StartingPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal HighestPrice { get; set; }
    public decimal LowestPrice { get; set; }
    public List<PriceEvent> SignificantEvents { get; set; } = new();
}

public class PriceEvent
{
    public DateTime Date { get; set; }
    public string EventType { get; set; } = string.Empty;
    public decimal PriceImpact { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class VolumeAnalysisPoint
{
    public DateTime Date { get; set; }
    public int Volume { get; set; }
    public int NewListings { get; set; }
    public int SoldListings { get; set; }
    public decimal VelocityIndex { get; set; }
}