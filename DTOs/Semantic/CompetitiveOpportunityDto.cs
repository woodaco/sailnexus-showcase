namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for competitive opportunities
/// </summary>
public class CompetitiveOpportunityDto
{
    public string OpportunityType { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Potential { get; set; }
    public decimal Feasibility { get; set; }
    public string Market { get; set; } = "";
    public List<string> RequiredActions { get; set; } = new();
}