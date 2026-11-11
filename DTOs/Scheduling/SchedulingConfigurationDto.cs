namespace SailNexus.DTOs.Scheduling;

public class SchedulingConfigurationDto
{
    public int MaxConcurrentScrapers { get; set; }
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";
    public int MinDelayBetweenScrapersSeconds { get; set; }
    public string[] AvailableStrategies { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Request DTO for updating scheduling configuration.
/// </summary>
public class UpdateSchedulingConfigRequest
{
    public int MaxConcurrentScrapers { get; set; } = 5;
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";
    public int MinDelayBetweenScrapersSeconds { get; set; } = 30;
}

/// <summary>
/// DTO for real-time scheduling status showing current scraper activity.
/// </summary>
public class RealtimeSchedulingStatusDto
{
    public int CurrentlyRunning { get; set; }
    public int MaxConcurrent { get; set; }
    public int PendingInQueue { get; set; }
    public string ActiveStrategy { get; set; } = "RoundRobin";
    public List<RunningScraperInfo> RunningScrapers { get; set; } = new();
}

/// <summary>
/// Information about a currently running scraper job.
/// </summary>
public class RunningScraperInfo
{
    public int JobId { get; set; }
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public double ElapsedMinutes { get; set; }
}
