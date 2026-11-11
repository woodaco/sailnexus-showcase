namespace SailNexus.DTOs.Scrapers;

public class TemplateSearchRequest
{
    public string? Query { get; set; }
    public TemplateDifficultyLevel? DifficultyLevel { get; set; }
    public List<string> Tags { get; set; } = new();
    public bool? IsBuiltIn { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SortBy { get; set; } = "name";
    public string SortOrder { get; set; } = "asc";
}