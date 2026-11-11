namespace SailNexus.DTOs.Location;

/// <summary>
/// Geographic market intelligence data transfer object
/// </summary>
public class GeographicMarketIntelligenceDto
{
    public int Id { get; set; }

    // Location Context
    public int? MarinaId { get; set; }
    public int? GeographicRegionId { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }

    // Demand Metrics
    public decimal UserDemandScore { get; set; }
    public decimal InventoryTurnover { get; set; }
    public decimal SeasonalDemandVariance { get; set; }
    public decimal AverageDaysOnMarket { get; set; }

    // Market Performance
    public decimal PriceAppreciationRate { get; set; }
    public decimal NegotiationStrength { get; set; }

    // Travel & Logistics
    public decimal AverageTransportCost { get; set; }
    public decimal FlightAccessibility { get; set; }
    public string? LogisticsNotes { get; set; }

    // Risk Factors
    public decimal WeatherRiskScore { get; set; }
    public decimal EconomicStability { get; set; }
    public string? InsuranceConsiderations { get; set; }

    // Market Intelligence
    public decimal MedianPrice { get; set; }
    public decimal AveragePrice { get; set; }
    public int ActiveListingsCount { get; set; }
    public int SoldListingsLast6Months { get; set; }
    public decimal MarketVelocity { get; set; }

    public DateTime AnalysisDate { get; set; }
}
