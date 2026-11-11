namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Represents a top performer (manufacturer/make) in the market analytics.
/// </summary>
public class TopPerformerDto
{
    /// <summary>
    /// Ranking position (1 = top performer).
    /// </summary>
    public int Rank { get; set; }

    /// <summary>
    /// Name of the boat manufacturer.
    /// </summary>
    public string Manufacturer { get; set; } = string.Empty;

    /// <summary>
    /// Total number of active listings.
    /// </summary>
    public int Volume { get; set; }

    /// <summary>
    /// Formatted average price string (e.g., "$125,000").
    /// </summary>
    public string AvgPrice { get; set; } = "$0";

    /// <summary>
    /// Raw numeric value of the average price.
    /// </summary>
    public decimal AvgPriceValue { get; set; }

    /// <summary>
    /// Formatted change string (e.g., "+5.2%", "-3.1%").
    /// </summary>
    public string Change { get; set; } = "+0%";

    /// <summary>
    /// Raw numeric value of the change percentage.
    /// </summary>
    public decimal ChangePercent { get; set; }

    /// <summary>
    /// Number of new listings in the past 30 days.
    /// </summary>
    public int NewListings30d { get; set; }

    /// <summary>
    /// Number of sold listings in the past 30 days.
    /// </summary>
    public int SoldListings30d { get; set; }

    /// <summary>
    /// Market share as a percentage (0-100).
    /// </summary>
    public decimal MarketShare { get; set; }

    /// <summary>
    /// Performance trend: "up", "down", or "stable".
    /// </summary>
    public string Trend { get; set; } = "stable";
}
