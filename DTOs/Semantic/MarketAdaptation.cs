namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Market intelligence adaptation
/// </summary>
public class MarketAdaptation
{
    /// <summary>
    /// Market segment affected
    /// </summary>
    public string MarketSegment { get; set; } = "";

    /// <summary>
    /// Type of market intelligence adaptation
    /// </summary>
    public string AdaptationType { get; set; } = "";

    /// <summary>
    /// Market pattern discovered
    /// </summary>
    public string PatternDiscovered { get; set; } = "";

    /// <summary>
    /// Adaptation strategy applied
    /// </summary>
    public string Strategy { get; set; } = "";

    /// <summary>
    /// Impact on market predictions
    /// </summary>
    public decimal PredictionImpact { get; set; }

    /// <summary>
    /// Model parameters updated
    /// </summary>
    public Dictionary<string, decimal> ModelUpdates { get; set; } = new();

    /// <summary>
    /// Confidence in market adaptation
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Historical accuracy improvement
    /// </summary>
    public decimal AccuracyImprovement { get; set; }
}