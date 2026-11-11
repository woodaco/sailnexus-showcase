namespace SailNexus.Models.Enums;

/// <summary>
/// Market position assessment from AI analysis, indicating how a listing is priced relative to market value
/// </summary>
public enum MarketPosition
{
    /// <summary>Priced below market value - potential deal</summary>
    Undervalued = 0,
    /// <summary>Priced at or near market value</summary>
    Fair = 1,
    /// <summary>Slightly above market value</summary>
    SlightlyOverpriced = 2,
    /// <summary>Significantly above market value</summary>
    Overpriced = 3
}
