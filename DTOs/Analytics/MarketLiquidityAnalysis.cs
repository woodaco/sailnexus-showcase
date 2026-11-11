using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Analytics;

public class MarketLiquidityAnalysis
{
    public string TimeToSellEstimate { get; set; } = "";

    public decimal PriceFlexibility { get; set; }

    public string MarketSize { get; set; } = "";

    public string GeographicReach { get; set; } = "";

    public string FinancingAvailability { get; set; } = "";

    public TradingVolumeMetrics TradingVolume { get; set; } = new();

    [JsonPropertyName("liquidityScore")]
    [Range(0, 100)]
    public int LiquidityScore { get; set; }
}