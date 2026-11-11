namespace SailNexus.DTOs.Common;

/// <summary>
/// DTO for system health status
/// </summary>
public class SystemHealthDto
{
    public string Status { get; set; } = "";
    public string OverallStatus { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public List<HealthComponentDto> Components { get; set; } = new();
}