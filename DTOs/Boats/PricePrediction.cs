namespace SailNexus.DTOs.Boats;

public class PricePrediction
{
    public DateTime Date { get; set; }
    public decimal PredictedPrice { get; set; }
    public decimal ConfidenceInterval { get; set; }
    public string Trend { get; set; } = ""; // increasing, decreasing, stable
}