using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleValidationRequest
{
    [Required]
    public string CronExpression { get; set; } = string.Empty;

    public string? TimeZone { get; set; }
}

public class ScheduleCalendarRequest
{
    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public string? TimeZone { get; set; }
}

public class ScheduleOptimizationRequest
{
    [Required]
    public List<int> ScraperConfigurationIds { get; set; } = new();
}