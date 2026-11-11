namespace SailNexus.DTOs.Common;

public class ApiHealthStatusDto
{
    public string Status { get; set; } = "Healthy";
    public Dictionary<string, ApiServiceHealthStatus> Services { get; set; } = new();
    public DateTime CheckedAt { get; set; }
    public DateTime Timestamp { get; set; }
    public string? Version { get; set; }
    public TimeSpan Uptime { get; set; }
    public long MemoryUsageMB { get; set; }
    public double CpuUsagePercent { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}

public class ApiServiceHealthStatus
{
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = "Healthy";
    public string? Version { get; set; }
    public DateTime LastChecked { get; set; }
    public long ResponseTimeMs { get; set; }
    public string? Message { get; set; }
}