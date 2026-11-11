namespace SailNexus.DTOs.Common;

/// <summary>
/// Structured duration for frontend compatibility
/// </summary>
public class DurationDto
{
    public double TotalMinutes { get; set; }
    public double TotalSeconds { get; set; }
    public double TotalMilliseconds { get; set; }
}