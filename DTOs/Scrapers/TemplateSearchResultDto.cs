namespace SailNexus.DTOs.Scrapers;

public class TemplateSearchResultDto
{
    public List<ScraperTemplateDto> Templates { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public Dictionary<string, int> DifficultyLevelCounts { get; set; } = new();
    public List<string> AvailableTags { get; set; } = new();
}