namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for adaptive learning events
/// </summary>
public class LearningEventDto
{
    public string Id { get; set; } = "";
    public string EventType { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public int? RuleId { get; set; }
    public string? RuleName { get; set; }
    public string Description { get; set; } = "";
    public string Impact { get; set; } = "";
    public Dictionary<string, object> Metrics { get; set; } = new();
}

/// <summary>
/// Filter DTO for learning events query
/// </summary>
public class LearningEventsFilters
{
    public int? ScraperId { get; set; }
    public string? EventType { get; set; }
    public string? Impact { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? Limit { get; set; } = 50;
}