namespace SailNexus.DTOs.Analytics;

public class SystemMonitoringDto
{
    public string Service { get; set; } = "sailboat_nexus";

    public string OverallStatus { get; set; } = "unknown";

    public string Version { get; set; } = "1.0.0";

    public string Timestamp { get; set; } = DateTime.UtcNow.ToString("o");

    public SystemResourcesDto SystemResources { get; set; } = new();

    public ComponentsStatusDto Components { get; set; } = new();

    public PerformanceStatsDto PerformanceStats { get; set; } = new();
}

public class SystemResourcesDto
{
    public double CpuPercent { get; set; }

    public double MemoryPercent { get; set; }

    public double DiskPercent { get; set; }

    public int NetworkConnections { get; set; }

    public double UptimeSeconds { get; set; }
}

public class ComponentsStatusDto
{
    public SystemComponentHealthDto Database { get; set; } = new();

    public SystemComponentHealthDto Flaresolverr { get; set; } = new();

    public SystemComponentHealthDto Llm { get; set; } = new();

    public ScraperComponentDto Scrapers { get; set; } = new();

    public ApiServerComponentDto ApiServer { get; set; } = new();
}

public class SystemComponentHealthDto
{
    public string Status { get; set; } = "unknown";

    public string Details { get; set; } = "";

    public double? ResponseTime { get; set; }
}

public class ScraperComponentDto
{
    public string Status { get; set; } = "unknown";

    public int ActiveRuns { get; set; }

    public string Details { get; set; } = "";
}

public class ApiServerComponentDto
{
    public string Status { get; set; } = "healthy";

    public int RequestsPerMinute { get; set; }

    public double AverageResponseTime { get; set; }
}

public class PerformanceStatsDto
{
    public int TotalRequests { get; set; }

    public int SuccessfulRequests { get; set; }

    public int FailedRequests { get; set; }

    public double AverageResponseTime { get; set; }

    public double ErrorRate { get; set; }
}
