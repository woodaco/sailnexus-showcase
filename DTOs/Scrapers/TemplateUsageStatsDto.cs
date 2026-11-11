namespace SailNexus.DTOs.Scrapers;

public class TemplateUsageStatsDto
{
    public int TemplateId { get; set; }
    public int UsageCount { get; set; }
    public int TotalUsages { get; set; }
    public DateTime? LastUsed { get; set; }
    public DateTime? LastUsedDate { get; set; }
    public int ActiveScrapersCount { get; set; }
    public int ActiveScrapers { get; set; }
    public double AverageSuccessRate { get; set; }
    public List<string> PopularParameterValues { get; set; } = new();
    public Dictionary<string, int> UsageByMonth { get; set; } = new();
}