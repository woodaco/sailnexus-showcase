namespace SailNexus.DTOs.Analytics;

public class PricePredictionModelDto
{
    public string ModelId { get; set; } = string.Empty;
    public decimal Accuracy { get; set; }
    public DateTime LastTrained { get; set; }
    public int TrainingDataSize { get; set; }
    public Dictionary<string, decimal> FeatureImportance { get; set; } = new();
    public List<string> PredictiveFeatures { get; set; } = new();
}