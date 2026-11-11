namespace SailNexus.DTOs.Boats;

public class AlternativeOption
{
    public string Type { get; set; } = ""; // similar_boat, different_location, adjust_budget
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public string EstimatedImpact { get; set; } = "";
    public List<BoatRecommendationDto> Boats { get; set; } = new();
    public string Reasoning { get; set; } = "";
    public decimal PotentialSavings { get; set; }
    public List<int> BoatIds { get; set; } = new();
    public decimal AvgPrice { get; set; }
    public int Count { get; set; }
}