namespace SailNexus.DTOs.Analytics;

public class PlatformAnalyticsResponse
{
    public InventoryHealthMetrics InventoryHealth { get; set; } = new();
    public ScrapingPerformanceMetrics ScrapingPerformance { get; set; } = new();
    public DataQualityMetrics DataQuality { get; set; } = new();
    public SystemUtilizationMetrics SystemUtilization { get; set; } = new();
}

public class InventoryHealthMetrics
{
    public int TotalActiveListings { get; set; }
    public int NewListingsToday { get; set; }
    public int StaleListings { get; set; }
    public decimal InventoryTurnoverRate { get; set; }
    public Dictionary<string, int> ListingsByPlatform { get; set; } = new();
    public decimal AverageListingAge { get; set; }
}

public class ScrapingPerformanceMetrics
{
    public int TotalScrapersActive { get; set; }
    public int SuccessfulRunsToday { get; set; }
    public int FailedRunsToday { get; set; }
    public decimal SuccessRate { get; set; }
    public decimal AverageRunDuration { get; set; }
    public List<ScraperStatusInfo> ScraperStatuses { get; set; } = new();
}

public class ScraperStatusInfo
{
    public string ScraperConfigurationId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime LastRun { get; set; }
    public int ItemsScraped { get; set; }
}

public class DataQualityMetrics
{
    public decimal OverallQualityScore { get; set; }
    public int CompleteListings { get; set; }
    public int IncompleteListings { get; set; }
    public int DuplicateListings { get; set; }
    public List<QualityIssue> TopIssues { get; set; } = new();
}

public class QualityIssue
{
    public string IssueType { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Severity { get; set; } = string.Empty;
}

public class SystemUtilizationMetrics
{
    public decimal CpuUsage { get; set; }
    public decimal MemoryUsage { get; set; }
    public decimal DiskUsage { get; set; }
    public int ActiveConnections { get; set; }
    public int QueuedJobs { get; set; }
    public decimal ApiResponseTime { get; set; }
}