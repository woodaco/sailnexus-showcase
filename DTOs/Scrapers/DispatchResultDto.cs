namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Dispatch result for parallel crawling operations
/// </summary>
public class DispatchResultDto
{
    public string TaskId { get; set; } = "";
    public float MemoryUsage { get; set; } // Memory in MB
    public float PeakMemory { get; set; } // Peak memory in MB
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string? ErrorMessage { get; set; }
}