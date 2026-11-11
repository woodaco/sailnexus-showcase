namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for generating market insights
/// </summary>
public class GenerateMarketInsightsRequest
{
    public string? UserId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<int>? ScraperIds { get; set; }
    public string? InsightType { get; set; } = "comprehensive";
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class MarketInsightsResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public SemanticInsightsReport Insights { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
    public InsightsTimeRange? TimeRange { get; set; }
    public List<InsightSummaryDto> Summary { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public class InsightsTimeRange
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int DaysCovered => (ToDate - FromDate).Days;
}

// Using InsightSummary from IntelligenceResults.cs - removed duplicate