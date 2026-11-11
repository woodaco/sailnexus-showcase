namespace SailNexus.DTOs.Scrapers;

public class WebsiteStructureAnalysis
{
    public string LayoutType { get; set; } = string.Empty; // grid, list, cards
    public string ContainerSelector { get; set; } = string.Empty;
    public List<DetectedField> DetectedFields { get; set; } = new();
    public PaginationInfo Pagination { get; set; } = new();
    public List<string> ImageSelectors { get; set; } = new();
    public List<string> LinkSelectors { get; set; } = new();
    public int EstimatedItemCount { get; set; }
    public string Framework { get; set; } = string.Empty; // React, Vue, vanilla, etc.
}