namespace SailNexus.DTOs.Common;

/// <summary>
/// DTO for individual health component status
/// </summary>
public class HealthComponentDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public string Message { get; set; } = "";
}