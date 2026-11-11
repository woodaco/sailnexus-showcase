namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for trend predictions
/// </summary>
public class TrendPredictionDto
{
    public string TimeHorizon { get; set; } = "";
    public decimal PredictedValue { get; set; }
    public decimal PredictionConfidence { get; set; }
    public string PredictionBasis { get; set; } = "";
    public List<string> RiskFactors { get; set; } = new();
}