namespace SailNexus.DTOs.Semantic;

public class CompetitivePositionDto
{
    public List<string> CoreStrengths { get; set; } = new();
    public List<string> KeyWeaknesses { get; set; } = new();
    public List<string> CompetitiveAdvantages { get; set; } = new();
    public List<string> VulnerabilityAreas { get; set; } = new();
    public decimal OverallPositionScore { get; set; }
}