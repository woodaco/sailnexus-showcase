namespace SailNexus.DTOs.Scrapers;

public class CreateScraperFromTemplateRequest
{
    public int TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string? ScheduleCron { get; set; }
    public int? IntervalMinutes { get; set; }
    public Dictionary<string, object> ParameterValues { get; set; } = new();
    public bool IsActive { get; set; } = true;
    public string? TimeZone { get; set; }
}