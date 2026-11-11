namespace SailNexus.DTOs.Semantic;

public class CompetitorAnalysisDto
{
    public string CompetitorId { get; set; } = "";
    public string CompetitorName { get; set; } = "";
    public decimal MarketShare { get; set; }
    public decimal CompetitiveStrength { get; set; }
    public string CompetitivePosition { get; set; } = "";
    public List<string> KeyStrengths { get; set; } = new();
    public List<string> KeyWeaknesses { get; set; } = new();
    public List<string> DifferentiationFactors { get; set; } = new();
    public CompetitorMetricsDto Metrics { get; set; } = new();
}