namespace SailNexus.DTOs.Scheduling;

public class ScheduleValidationResultDto
{
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<ScheduleValidationError> Errors { get; set; } = new();
    public List<ScheduleValidationWarning> Warnings { get; set; } = new();
    public ScheduleAnalysisDto Analysis { get; set; } = new();
}

public class ScheduleValidationError
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Field { get; set; }
}

public class ScheduleValidationWarning
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Suggestion { get; set; }
}

public class ScheduleAnalysisDto
{
    public string CronExpression { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TimeZone { get; set; } = string.Empty;
    public List<DateTime> NextExecutions { get; set; } = new();
    public double AverageIntervalHours { get; set; }
    public int ExecutionsPerDay { get; set; }
    public int ExecutionsPerWeek { get; set; }
    public List<string> PeakHours { get; set; } = new();
    public bool HasWeekendExecutions { get; set; }
    public bool HasNightTimeExecutions { get; set; }
}