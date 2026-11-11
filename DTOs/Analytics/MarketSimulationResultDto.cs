namespace SailNexus.DTOs.Analytics;

public class MarketSimulationResultDto
{
    public string ScenarioName { get; set; } = string.Empty;
    public Dictionary<string, decimal> PredictedMetrics { get; set; } = new();
    public List<SimulationEvent> Timeline { get; set; } = new();
    public decimal ConfidenceScore { get; set; }
    public List<string> KeyInsights { get; set; } = new();
}