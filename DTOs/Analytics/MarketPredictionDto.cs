using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Market prediction data transfer object
/// </summary>
public class MarketPredictionDto
{
    [Key]
    public int Id { get; set; }

    public string PredictionId { get; set; } = "";

    /// <summary>
    /// Type of market prediction
    /// </summary>
    public string PredictionType { get; set; } = "";

    /// <summary>
    /// Category of the prediction (price, demand, inventory, etc.)
    /// </summary>
    public string Category { get; set; } = "";

    /// <summary>
    /// Predicted value or outcome
    /// </summary>
    public string PredictedValue { get; set; } = "";

    /// <summary>
    /// Numerical prediction value (if applicable)
    /// </summary>
    public decimal? NumericValue { get; set; }

    /// <summary>
    /// Confidence score for this prediction (0.0 - 1.0)
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Timeframe for this prediction
    /// </summary>
    public string Timeframe { get; set; } = "";

    /// <summary>
    /// Target date for prediction fulfillment
    /// </summary>
    public DateTime? TargetDate { get; set; }

    /// <summary>
    /// Market segment this prediction applies to
    /// </summary>
    public string MarketSegment { get; set; } = "";

    /// <summary>
    /// Geographic scope of the prediction
    /// </summary>
    public string GeographicScope { get; set; } = "";

    /// <summary>
    /// Factors supporting this prediction
    /// </summary>
    public List<string> SupportingFactors { get; set; } = new();

    /// <summary>
    /// Risk factors that could affect the prediction
    /// </summary>
    public List<string> RiskFactors { get; set; } = new();

    /// <summary>
    /// Historical data supporting the prediction
    /// </summary>
    public List<string> HistoricalBasis { get; set; } = new();

    /// <summary>
    /// Methodology used for the prediction
    /// </summary>
    public string Methodology { get; set; } = "";

    /// <summary>
    /// Potential impact of this prediction
    /// </summary>
    public string PotentialImpact { get; set; } = "";

    public List<string> RelatedPredictions { get; set; } = new();

    /// <summary>
    /// When this prediction was made
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this prediction should be evaluated
    /// </summary>
    public DateTime? EvaluationDate { get; set; }

    /// <summary>
    /// Current status of the prediction (pending, fulfilled, failed, etc.)
    /// </summary>
    public string Status { get; set; } = "pending";
}