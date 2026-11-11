namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Request DTO for triggering system validation
/// </summary>
public class TriggerValidationRequestDto
{
    public List<string> ValidationScope { get; set; } = new();
    public string Priority { get; set; } = "normal";
    public bool IncludePerformanceBenchmarks { get; set; } = true;
    public bool IncludeDataIntegrityChecks { get; set; } = true;
    public Dictionary<string, object> ValidationOptions { get; set; } = new();
}

/// <summary>
/// Response DTO for validation trigger request
/// </summary>
public class TriggerValidationResponseDto
{
    public bool Success { get; set; }
    public string ValidationId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int EstimatedDurationMinutes { get; set; }
    public List<string> ValidationScope { get; set; } = new();
    public DateTime StartedAt { get; set; }
    public string ProgressUrl { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for validation progress tracking
/// </summary>
public class ValidationProgressResponseDto
{
    public bool Success { get; set; }
    public ValidationProgressDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class ValidationProgressDataDto
{
    public string ValidationId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public string CurrentStage { get; set; } = string.Empty;
    public List<string> StagesCompleted { get; set; } = new();
    public List<string> StagesRemaining { get; set; } = new();
    public DateTime? EstimatedCompletion { get; set; }
    public int IssuesFound { get; set; }
    public int Warnings { get; set; }
    public List<ValidationIssueDto> Issues { get; set; } = new();
    public ValidationResultSummaryDto? Results { get; set; }
}

/// <summary>
/// Validation issue found during system validation
/// </summary>
public class ValidationIssueDto
{
    public string Severity { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public Dictionary<string, object> Details { get; set; } = new();
    public DateTime DetectedAt { get; set; }
}

/// <summary>
/// Summary of validation results when completed
/// </summary>
public class ValidationResultSummaryDto
{
    public string OverallStatus { get; set; } = string.Empty;
    public double OverallScore { get; set; }
    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int FailedChecks { get; set; }
    public int WarningChecks { get; set; }
    public Dictionary<string, ComponentValidationResultDto> ComponentResults { get; set; } = new();
    public List<string> CriticalIssues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public Dictionary<string, double> PerformanceBenchmarks { get; set; } = new();
}

/// <summary>
/// Validation results for a specific component
/// </summary>
public class ComponentValidationResultDto
{
    public string ComponentName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double Score { get; set; }
    public int Checks { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Warnings { get; set; }
    public List<ValidationIssueDto> Issues { get; set; } = new();
    public Dictionary<string, object> Metrics { get; set; } = new();
}