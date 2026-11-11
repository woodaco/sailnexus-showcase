namespace SailNexus.DTOs.Analytics;

public class ListingSuccessProbabilityDto
{
    public int ListingId { get; set; }
    public decimal SuccessProbability { get; set; }
    public Dictionary<string, decimal> SuccessFactors { get; set; } = new();
    public List<string> ImprovementSuggestions { get; set; } = new();
    public int EstimatedDaysToSale { get; set; }
}