namespace SailNexus.DTOs.Semantic;

public class MarketForecastDto
{
    public string ForecastId { get; set; } = "";
    public string MarketCategory { get; set; } = "";
    public string ForecastType { get; set; } = "";
    public string TimeHorizon { get; set; } = "";
    public DateTime ForecastDate { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public decimal ConfidenceLevel { get; set; }

    /// <summary>
    /// Price forecasts
    /// </summary>
    public PriceForecastDto? PriceForecast { get; set; }

    /// <summary>
    /// Demand forecasts
    /// </summary>
    public DemandForecastDto? DemandForecast { get; set; }

    /// <summary>
    /// Supply forecasts
    /// </summary>
    public SupplyForecastDto? SupplyForecast { get; set; }

    /// <summary>
    /// Market trend forecasts
    /// </summary>
    public List<TrendForecastDto> TrendForecasts { get; set; } = new();

    /// <summary>
    /// Risk factors for this forecast
    /// </summary>
    public List<ForecastRiskFactorDto> RiskFactors { get; set; } = new();

    /// <summary>
    /// Economic indicators influencing this forecast
    /// </summary>
    public List<EconomicIndicatorDto> EconomicIndicators { get; set; } = new();
}

public class PriceForecastDto
{
    public decimal CurrentAveragePrice { get; set; }
    public decimal ForecastAveragePrice { get; set; }
    public decimal ExpectedChange { get; set; }
    public decimal ExpectedChangePercentage { get; set; }
    public decimal PriceVolatility { get; set; }
    public List<PriceForecastDataPointDto> ForecastPoints { get; set; } = new();
}

/// <summary>
/// DTO for price forecast data points
/// </summary>
public class PriceForecastDataPointDto
{
    public DateTime Date { get; set; }
    public decimal ForecastPrice { get; set; }
    public decimal LowerBound { get; set; }
    public decimal UpperBound { get; set; }
    public decimal Confidence { get; set; }
}

public class DemandForecastDto
{
    public int CurrentDemandLevel { get; set; }
    public int ForecastDemandLevel { get; set; }
    public decimal DemandChangePercentage { get; set; }
    public string DemandTrend { get; set; } = "";
    public List<string> DemandDrivers { get; set; } = new();
}

public class SupplyForecastDto
{
    public int CurrentSupplyLevel { get; set; }
    public int ForecastSupplyLevel { get; set; }
    public decimal SupplyChangePercentage { get; set; }
    public string SupplyTrend { get; set; } = "";
    public List<string> SupplyConstraints { get; set; } = new();
}

public class TrendForecastDto
{
    public string TrendType { get; set; } = "";
    public string TrendName { get; set; } = "";
    public string ForecastDirection { get; set; } = "";
    public decimal TrendStrength { get; set; }
    public decimal Probability { get; set; }
    public string Impact { get; set; } = "";
}

/// <summary>
/// DTO for forecast risk factors
/// </summary>
public class ForecastRiskFactorDto
{
    public string RiskType { get; set; } = "";
    public string RiskName { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Probability { get; set; }
    public string Impact { get; set; } = "";
    public string Mitigation { get; set; } = "";
}

/// <summary>
/// DTO for economic indicators
/// </summary>
public class EconomicIndicatorDto
{
    public string IndicatorName { get; set; } = "";
    public decimal CurrentValue { get; set; }
    public decimal ForecastValue { get; set; }
    public decimal InfluenceWeight { get; set; }
    public string TrendDirection { get; set; } = "";
}