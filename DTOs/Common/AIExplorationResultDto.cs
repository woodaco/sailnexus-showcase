namespace SailNexus.DTOs.Common;

public class AIExplorationResultDto
{
    public bool Success { get; set; }
    public string StartingUrl { get; set; } = "";
    public int TotalListingsFound { get; set; }
    public int UniqueListingsDiscovered { get; set; }
    public int NavigationSteps { get; set; }
    public TimeSpan ExplorationDuration { get; set; }
    public string? ErrorMessage { get; set; }
    public List<string> DiscoveredUrls { get; set; } = new();
}