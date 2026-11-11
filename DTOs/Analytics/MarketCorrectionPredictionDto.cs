namespace SailNexus.DTOs.Analytics;

public class MarketCorrectionPredictionDto
{
    public string Category { get; set; } = string.Empty;
    public bool CorrectionExpected { get; set; }
    public decimal Probability { get; set; }
    public string ExpectedTimeframe { get; set; } = string.Empty;
    public decimal EstimatedMagnitude { get; set; }
    public List<string> TriggerEvents { get; set; } = new();
}