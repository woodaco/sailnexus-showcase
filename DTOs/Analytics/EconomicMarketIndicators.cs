
namespace SailNexus.DTOs.Analytics;

public class EconomicMarketIndicators
{
    public decimal InterestRates { get; set; }

    public decimal InflationRate { get; set; }

    public decimal DisposableIncomeIndex { get; set; }

    public string LuxurySpendingTrend { get; set; } = "";

    public string FuelPriceImpact { get; set; } = "";

    public decimal CurrencyStrength { get; set; }

    public string EconomicOutlook { get; set; } = "";

    public decimal ConsumerConfidence { get; set; }
}