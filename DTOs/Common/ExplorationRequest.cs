namespace SailNexus.DTOs.Common;

public class ExplorationRequest
{
    public string StartingUrl { get; set; } = "";
    public string? SearchQuery { get; set; }
    public int? MaxSteps { get; set; }
    public int? MaxListings { get; set; }
    public int? TimeoutMinutes { get; set; }
}