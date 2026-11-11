using SailNexus.Models.Enums;
using SailNexus.Models.Scheduling;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Inline request DTOs for the schedule-admin controller family. Kept in
/// one file because every record is tiny and only referenced by one
/// controller in <c>Controllers/Scheduling/</c>; promoting them into
/// <c>DTOs/Scheduling/</c> would just spread the declarations without
/// adding callers.
/// </summary>
public record BulkUpdateJobsRequest(IEnumerable<int> JobIds, JobStatus? Status = null, JobPriority? Priority = null);
public record BulkDeleteJobsRequest(IEnumerable<int> JobIds);
public record BulkRescheduleJobsRequest(IEnumerable<int> JobIds, TimeSpan Offset);
public record ImportJobsRequest(DateTime StartDate, DateTime EndDate);

public record CompleteExecutionRequest(string? Result = null, double? DataQualityScore = null);
public record FailExecutionRequest(string ErrorMessage, double? CompletionPercentage = null);
public record ResolveConflictRequest(string ResolutionMethod, string? Notes = null);
public record UpdateRecurrenceRequest(RecurrenceType RecurrenceType, string? CronExpression = null);
public record ValidateCronRequest(string CronExpression);
public record PreviewCronRequest(string CronExpression, int Count = 10, DateTime? StartFrom = null);
public record GenerateAnalyticsRequest(DateTime FromDate, DateTime ToDate);
public record OptimizeScheduleRequest(DateTime FromDate, DateTime ToDate);
public record CleanupJobsRequest(DateTime BeforeDate);
