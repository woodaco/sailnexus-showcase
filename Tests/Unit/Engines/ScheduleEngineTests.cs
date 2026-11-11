using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Scheduling;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for ScheduleEngine - scheduling intelligence, conflict detection,
/// recurrence/cron handling, retry logic, and analytics.
/// </summary>
public class ScheduleEngineTests : TestBase
{
    private readonly ScheduleEngine _sut;
    private readonly Mock<ILogger<ScheduleEngine>> _mockLogger;

    public ScheduleEngineTests()
    {
        _mockLogger = CreateMockLogger<ScheduleEngine>();
        _sut = new ScheduleEngine(_mockLogger.Object);
    }

    #region Helpers

    private static ScheduledJob CreateJob(
        int id = 1,
        int? scraperConfigurationId = 1,
        DateTime? start = null,
        DateTime? end = null,
        DateTime? scheduledTime = null,
        JobPriority priority = JobPriority.Normal,
        JobStatus status = JobStatus.Scheduled,
        int? estimatedDurationMinutes = 60,
        bool isRecurring = false,
        string? cronExpression = null,
        string jobName = "Test Job",
        int retryCount = 0,
        int maxRetries = 3,
        int retryDelayMinutes = 5,
        int totalExecutions = 0,
        int totalSuccessfulExecutions = 0,
        int failureCount = 0)
    {
        var s = start ?? new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        var e = end ?? s.AddMinutes(estimatedDurationMinutes ?? 60);
        return new ScheduledJob
        {
            Id = id,
            ScraperConfigurationId = scraperConfigurationId,
            StartTime = s,
            EndTime = e,
            ScheduledTime = scheduledTime ?? s,
            Priority = priority,
            Status = status,
            EstimatedDurationMinutes = estimatedDurationMinutes,
            RecurrenceType = isRecurring ? RecurrenceType.Daily : RecurrenceType.None,
            CronExpression = cronExpression,
            JobName = jobName,
            RetryCount = retryCount,
            MaxRetries = maxRetries,
            RetryDelayMinutes = retryDelayMinutes,
            TotalExecutions = totalExecutions,
            TotalSuccessfulExecutions = totalSuccessfulExecutions,
            FailureCount = failureCount
        };
    }

    private static ScheduledJobExecution CreateExecution(
        int id = 1,
        int scheduledJobId = 1,
        JobStatus status = JobStatus.Completed,
        double? durationSeconds = 300,
        double? cpuUsagePercent = null)
    {
        return new ScheduledJobExecution
        {
            Id = id,
            ScheduledJobId = scheduledJobId,
            StartedAt = DateTime.UtcNow.AddMinutes(-5),
            CompletedAt = DateTime.UtcNow,
            Status = status,
            DurationSeconds = durationSeconds,
            CpuUsagePercent = cpuUsagePercent
        };
    }

    #endregion

    #region DetectConflictsAsync

    [Fact]
    public async Task DetectConflictsAsync_OverlappingJobs_ReturnsConflicts()
    {
        // Arrange - two jobs that overlap in time with the same scraper
        var job = CreateJob(id: 1, scraperConfigurationId: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        var existingJobs = new[]
        {
            CreateJob(id: 2, scraperConfigurationId: 1,
                start: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 30, 0, DateTimeKind.Utc))
        };

        var conflicts = (await _sut.DetectConflictsAsync(job, existingJobs)).ToList();

        var conflict = Assert.Single(conflicts);
        Assert.Equal(1, conflict.PrimaryJobId);
        Assert.Equal(2, conflict.ConflictingJobId);
        Assert.NotEqual(conflict.PrimaryJobId, conflict.ConflictingJobId);
    }

    [Fact]
    public async Task DetectConflictsAsync_NonOverlappingJobs_ReturnsEmpty()
    {
        // Arrange - two jobs that do NOT overlap
        var job = CreateJob(id: 1, scraperConfigurationId: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        var existingJobs = new[]
        {
            CreateJob(id: 2, scraperConfigurationId: 1,
                start: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc))
        };

        var conflicts = (await _sut.DetectConflictsAsync(job, existingJobs)).ToList();

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task DetectConflictsAsync_SameJobId_SkipsSelf()
    {
        // Arrange - job overlaps itself but should be skipped
        var job = CreateJob(id: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        var existingJobs = new[] { job };

        var conflicts = (await _sut.DetectConflictsAsync(job, existingJobs)).ToList();

        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task DetectConflictsAsync_MultipleOverlaps_ReturnsAllConflicts()
    {
        var job = CreateJob(id: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc));

        var existingJobs = new[]
        {
            CreateJob(id: 2, start: new DateTime(2025, 6, 1, 9, 30, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc)),
            CreateJob(id: 3, start: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 4, start: new DateTime(2025, 6, 1, 14, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 15, 0, 0, DateTimeKind.Utc)) // no overlap
        };

        var conflicts = (await _sut.DetectConflictsAsync(job, existingJobs)).ToList();

        // Assert - jobs 2 and 3 overlap with job 1, job 4 does not
        Assert.Equal(2, conflicts.Count);
        Assert.Contains(conflicts, c => c.ConflictingJobId == 2);
        Assert.Contains(conflicts, c => c.ConflictingJobId == 3);
        Assert.DoesNotContain(conflicts, c => c.ConflictingJobId == 4);
    }

    #endregion

    #region AnalyzeConflictAsync

    [Fact]
    public async Task AnalyzeConflictAsync_OverlappingSameScraper_ReturnsResourceConflict()
    {
        var primary = CreateJob(id: 1, scraperConfigurationId: 5,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));
        var conflicting = CreateJob(id: 2, scraperConfigurationId: 5,
            start: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 30, 0, DateTimeKind.Utc));

        var conflict = await _sut.AnalyzeConflictAsync(primary, conflicting);

        Assert.NotNull(conflict);
        Assert.Equal(ConflictType.ResourceConflict, conflict.Type);
        Assert.Equal(1, conflict.PrimaryJobId);
        Assert.Equal(2, conflict.ConflictingJobId);
    }

    [Fact]
    public async Task AnalyzeConflictAsync_OverlappingDifferentScraper_ReturnsTimeOverlap()
    {
        var primary = CreateJob(id: 1, scraperConfigurationId: 5,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));
        var conflicting = CreateJob(id: 2, scraperConfigurationId: 99,
            start: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 30, 0, DateTimeKind.Utc));

        var conflict = await _sut.AnalyzeConflictAsync(primary, conflicting);

        Assert.NotNull(conflict);
        Assert.Equal(ConflictType.TimeOverlap, conflict.Type);
    }

    [Fact]
    public async Task AnalyzeConflictAsync_NoOverlap_ReturnsNull()
    {
        var primary = CreateJob(id: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));
        var other = CreateJob(id: 2,
            start: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc));

        var conflict = await _sut.AnalyzeConflictAsync(primary, other);

        Assert.Null(conflict);
    }

    #endregion

    #region CalculateConflictSeverityAsync

    [Fact]
    public async Task CalculateConflictSeverityAsync_ResourceConflictLongDuration_ReturnsCritical()
    {
        // Arrange - resource conflict with > 120 min overlap
        var conflict = new ScheduleConflict
        {
            Type = ConflictType.ResourceConflict,
            ConflictStartTime = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            ConflictEndTime = new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc) // 180 min
        };

        var severity = await _sut.CalculateConflictSeverityAsync(conflict);

        Assert.Equal(ConflictSeverity.Critical, severity);
    }

    [Fact]
    public async Task CalculateConflictSeverityAsync_ResourceConflictShortDuration_ReturnsMinor()
    {
        // Arrange - resource conflict with < 30 min overlap
        var conflict = new ScheduleConflict
        {
            Type = ConflictType.ResourceConflict,
            ConflictStartTime = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            ConflictEndTime = new DateTime(2025, 6, 1, 10, 20, 0, DateTimeKind.Utc) // 20 min
        };

        var severity = await _sut.CalculateConflictSeverityAsync(conflict);

        Assert.Equal(ConflictSeverity.Minor, severity);
    }

    [Fact]
    public async Task CalculateConflictSeverityAsync_TimeOverlapVeryLong_ReturnsMajor()
    {
        // Arrange - time overlap > 240 min
        var conflict = new ScheduleConflict
        {
            Type = ConflictType.TimeOverlap,
            ConflictStartTime = new DateTime(2025, 6, 1, 8, 0, 0, DateTimeKind.Utc),
            ConflictEndTime = new DateTime(2025, 6, 1, 14, 0, 0, DateTimeKind.Utc) // 360 min
        };

        var severity = await _sut.CalculateConflictSeverityAsync(conflict);

        Assert.Equal(ConflictSeverity.Major, severity);
    }

    [Fact]
    public async Task CalculateConflictSeverityAsync_DependencyConflict_AlwaysCritical()
    {
        var conflict = new ScheduleConflict
        {
            Type = ConflictType.DependencyConflict,
            ConflictStartTime = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            ConflictEndTime = new DateTime(2025, 6, 1, 10, 5, 0, DateTimeKind.Utc) // even short
        };

        var severity = await _sut.CalculateConflictSeverityAsync(conflict);

        Assert.Equal(ConflictSeverity.Critical, severity);
    }

    #endregion

    #region CalculateConflictImpactScoreAsync

    [Fact]
    public async Task CalculateConflictImpactScoreAsync_ResourceConflict_BaseScore80()
    {
        // Arrange - default severity is 0 which maps to 1.0 multiplier via default case
        var conflict = new ScheduleConflict { Type = ConflictType.ResourceConflict, Severity = ConflictSeverity.Medium };

        var score = await _sut.CalculateConflictImpactScoreAsync(conflict);

        // Assert - base 80 * 1.0 (Medium) = 80
        Assert.Equal(80.0, score);
    }

    [Fact]
    public async Task CalculateConflictImpactScoreAsync_DependencyConflictCritical_CappedAt100()
    {
        // Arrange - base 100 * 2.0 (Critical) = 200, but capped at 100
        var conflict = new ScheduleConflict { Type = ConflictType.DependencyConflict, Severity = ConflictSeverity.Critical };

        var score = await _sut.CalculateConflictImpactScoreAsync(conflict);

        Assert.Equal(100.0, score);
    }

    [Fact]
    public async Task CalculateConflictImpactScoreAsync_TimeOverlapMinor_Returns20()
    {
        // Arrange - base 40 * 0.5 (Minor) = 20
        var conflict = new ScheduleConflict { Type = ConflictType.TimeOverlap, Severity = ConflictSeverity.Minor };

        var score = await _sut.CalculateConflictImpactScoreAsync(conflict);

        Assert.Equal(20.0, score);
    }

    #endregion

    #region CanAutoResolveConflictAsync

    [Fact]
    public async Task CanAutoResolveConflictAsync_TimeOverlapMinor_ReturnsTrue()
    {
        var conflict = new ScheduleConflict { Type = ConflictType.TimeOverlap, Severity = ConflictSeverity.Minor };
        var result = await _sut.CanAutoResolveConflictAsync(conflict);
        Assert.True(result, "Minor TimeOverlap conflicts should be auto-resolvable");
    }

    [Fact]
    public async Task CanAutoResolveConflictAsync_ResourceConflict_ReturnsFalse()
    {
        var conflict = new ScheduleConflict { Type = ConflictType.ResourceConflict, Severity = ConflictSeverity.Minor };
        var result = await _sut.CanAutoResolveConflictAsync(conflict);
        Assert.False(result, "ResourceConflicts should never be auto-resolvable regardless of severity");
    }

    [Fact]
    public async Task CanAutoResolveConflictAsync_TimeOverlapCritical_ReturnsFalse()
    {
        // Severity > Medium means cannot auto-resolve
        var conflict = new ScheduleConflict { Type = ConflictType.TimeOverlap, Severity = ConflictSeverity.Critical };
        var result = await _sut.CanAutoResolveConflictAsync(conflict);
        Assert.False(result, "Critical-severity conflicts should require manual resolution even for TimeOverlap");
    }

    #endregion

    #region CalculateScheduleEfficiencyScoreAsync

    [Fact]
    public async Task CalculateScheduleEfficiencyScoreAsync_EmptyJobs_Returns100()
    {
        var score = await _sut.CalculateScheduleEfficiencyScoreAsync(Array.Empty<ScheduledJob>());
        Assert.Equal(100.0, score);
    }

    [Fact]
    public async Task CalculateScheduleEfficiencyScoreAsync_NoConflicts_ReturnsHigh()
    {
        // Arrange - non-overlapping jobs
        var jobs = new[]
        {
            CreateJob(id: 1, start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 2, start: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc))
        };

        var score = await _sut.CalculateScheduleEfficiencyScoreAsync(jobs);

        // Assert - no conflicts so score should be 100
        Assert.Equal(100.0, score);
    }

    [Fact]
    public async Task CalculateScheduleEfficiencyScoreAsync_WithConflicts_ReturnsLower()
    {
        // Arrange - overlapping jobs on same scraper
        var jobs = new[]
        {
            CreateJob(id: 1, scraperConfigurationId: 1,
                start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 2, scraperConfigurationId: 1,
                start: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 30, 0, DateTimeKind.Utc))
        };

        var score = await _sut.CalculateScheduleEfficiencyScoreAsync(jobs);

        // Assert - conflicts exist so score should be < 100
        Assert.True(score < 100.0, $"Expected efficiency score < 100 due to overlapping jobs, but got {score}");
        Assert.InRange(score, 0.0, 100.0);
    }

    #endregion

    #region CalculateLoadBalancingScoreAsync

    [Fact]
    public async Task CalculateLoadBalancingScoreAsync_EmptyJobs_Returns100()
    {
        var score = await _sut.CalculateLoadBalancingScoreAsync(Array.Empty<ScheduledJob>());
        Assert.Equal(100.0, score);
    }

    [Fact]
    public async Task CalculateLoadBalancingScoreAsync_AllSameHour_ReturnsLower()
    {
        // Arrange - all jobs at 10:00 -> poorly balanced
        var jobs = Enumerable.Range(1, 5).Select(i =>
            CreateJob(id: i, start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc))).ToList();

        var score = await _sut.CalculateLoadBalancingScoreAsync(jobs);

        // Assert - all concentrated in one hour so score should be moderate to low
        Assert.True(score < 100.0, $"Expected load-balance score < 100 when all jobs share an hour, but got {score}");
        Assert.InRange(score, 0.0, 100.0);
    }

    #endregion

    #region OptimizeJobSchedulingTimeAsync

    [Fact]
    public async Task OptimizeJobSchedulingTimeAsync_NoConflicts_ReturnsOriginalTime()
    {
        var job = CreateJob(id: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc),
            scheduledTime: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc));
        var existingJobs = Array.Empty<ScheduledJob>();

        var optimized = await _sut.OptimizeJobSchedulingTimeAsync(job, existingJobs);

        Assert.Equal(new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc), optimized);
    }

    [Fact]
    public async Task OptimizeJobSchedulingTimeAsync_WithConflict_ReturnsLaterTime()
    {
        // Arrange - existing job covers 10-11, new job also wants 10-11
        var job = CreateJob(id: 1, scraperConfigurationId: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc),
            scheduledTime: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc));

        var existingJobs = new[]
        {
            CreateJob(id: 2, scraperConfigurationId: 1,
                start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc))
        };

        var optimized = await _sut.OptimizeJobSchedulingTimeAsync(job, existingJobs);

        // Assert - should find a later time slot to avoid the 10:00-11:00 conflict
        var originalTime = new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        Assert.True(optimized > originalTime,
            $"Expected optimized time to be later than {originalTime:O} to avoid existing job, but got {optimized:O}");
    }

    #endregion

    #region ValidateCronExpressionAsync

    [Fact]
    public async Task ValidateCronExpressionAsync_ValidExpression_ReturnsTrue()
    {
        const string cron = "0 0 * * *"; // every midnight
        var result = await _sut.ValidateCronExpressionAsync(cron);
        Assert.True(result, $"Expected '{cron}' to validate as a legal cron expression");
    }

    [Fact]
    public async Task ValidateCronExpressionAsync_InvalidExpression_ReturnsFalse()
    {
        const string cron = "not a cron";
        var result = await _sut.ValidateCronExpressionAsync(cron);
        Assert.False(result, $"Expected '{cron}' to be rejected as malformed cron");
    }

    [Fact]
    public async Task ValidateCronExpressionAsync_EveryFiveMinutes_ReturnsTrue()
    {
        const string cron = "*/5 * * * *";
        var result = await _sut.ValidateCronExpressionAsync(cron);
        Assert.True(result, $"Expected '{cron}' to validate as a legal cron expression");
    }

    #endregion

    #region CalculateNextExecutionTimeAsync

    [Fact]
    public async Task CalculateNextExecutionTimeAsync_NonRecurringJob_ReturnsNull()
    {
        var job = CreateJob(isRecurring: false, cronExpression: null);
        var result = await _sut.CalculateNextExecutionTimeAsync(job);
        Assert.Null(result);
    }

    [Fact]
    public async Task CalculateNextExecutionTimeAsync_RecurringWithCron_ReturnsNextTime()
    {
        // Arrange - every day at midnight
        var job = CreateJob(isRecurring: true, cronExpression: "0 0 * * *");
        job.LastSuccessTime = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        var result = await _sut.CalculateNextExecutionTimeAsync(job);

        Assert.NotNull(result);
        Assert.Equal(new DateTime(2025, 6, 2, 0, 0, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public async Task CalculateNextExecutionTimeAsync_InvalidCron_ReturnsNull()
    {
        var job = CreateJob(isRecurring: true, cronExpression: "invalid_cron");
        var result = await _sut.CalculateNextExecutionTimeAsync(job);
        Assert.Null(result);
    }

    #endregion

    #region PreviewCronScheduleAsync

    [Fact]
    public async Task PreviewCronScheduleAsync_ValidCron_ReturnsCorrectCount()
    {
        // Arrange - every day at noon
        var fromDate = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        var results = (await _sut.PreviewCronScheduleAsync("0 12 * * *", fromDate, 5)).ToList();

        Assert.Equal(5, results.Count);
        Assert.Equal(new DateTime(2025, 6, 1, 12, 0, 0), results[0]);
        Assert.Equal(new DateTime(2025, 6, 2, 12, 0, 0), results[1]);
    }

    [Fact]
    public async Task PreviewCronScheduleAsync_InvalidCron_ReturnsEmpty()
    {
        var results = (await _sut.PreviewCronScheduleAsync("bad cron", DateTime.UtcNow, 5)).ToList();
        Assert.Empty(results);
    }

    #endregion

    #region EstimateJobDurationAsync

    [Fact]
    public async Task EstimateJobDurationAsync_JobHasEstimate_ReturnsThat()
    {
        var job = CreateJob(estimatedDurationMinutes: 45);
        var result = await _sut.EstimateJobDurationAsync(job, Array.Empty<ScheduledJobExecution>());
        Assert.Equal(TimeSpan.FromMinutes(45), result);
    }

    [Fact]
    public async Task EstimateJobDurationAsync_NoEstimateWithHistory_ReturnsAverage()
    {
        var job = CreateJob(estimatedDurationMinutes: null);
        var executions = new[]
        {
            CreateExecution(id: 1, scheduledJobId: 1, status: JobStatus.Completed, durationSeconds: 120),
            CreateExecution(id: 2, scheduledJobId: 1, status: JobStatus.Completed, durationSeconds: 180),
            CreateExecution(id: 3, scheduledJobId: 1, status: JobStatus.Completed, durationSeconds: 150)
        };

        var result = await _sut.EstimateJobDurationAsync(job, executions);

        // Assert - average of 120, 180, 150 = 150 seconds
        Assert.Equal(TimeSpan.FromSeconds(150), result);
    }

    [Fact]
    public async Task EstimateJobDurationAsync_NoEstimateNoHistory_ReturnsDefault60Min()
    {
        var job = CreateJob(estimatedDurationMinutes: null);
        var result = await _sut.EstimateJobDurationAsync(job, Array.Empty<ScheduledJobExecution>());
        Assert.Equal(TimeSpan.FromMinutes(60), result);
    }

    #endregion

    #region ShouldRetryJobAsync

    [Fact]
    public async Task ShouldRetryJobAsync_RetryCountBelowMax_ReturnsTrue()
    {
        var job = CreateJob(retryCount: 1, maxRetries: 3);
        var failedExecution = CreateExecution(status: JobStatus.Failed);

        var result = await _sut.ShouldRetryJobAsync(job, failedExecution);
        Assert.True(result, "Job should be retryable when RetryCount (1) < MaxRetries (3)");
    }

    [Fact]
    public async Task ShouldRetryJobAsync_RetryCountAtMax_ReturnsFalse()
    {
        var job = CreateJob(retryCount: 3, maxRetries: 3);
        var failedExecution = CreateExecution(status: JobStatus.Failed);

        var result = await _sut.ShouldRetryJobAsync(job, failedExecution);
        Assert.False(result, "Job should not be retryable when RetryCount has reached MaxRetries (3 == 3)");
    }

    [Fact]
    public async Task ShouldRetryJobAsync_RetryCountAboveMax_ReturnsFalse()
    {
        var job = CreateJob(retryCount: 5, maxRetries: 3);
        var failedExecution = CreateExecution(status: JobStatus.Failed);

        var result = await _sut.ShouldRetryJobAsync(job, failedExecution);
        Assert.False(result, "Job should not be retryable when RetryCount (5) exceeds MaxRetries (3)");
    }

    #endregion

    #region CalculateBackoffDelayAsync

    [Fact]
    public async Task CalculateBackoffDelayAsync_FirstRetry_ReturnsBaseDelay()
    {
        // 2^0 = 1 * base
        var result = await _sut.CalculateBackoffDelayAsync(0, TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(10), result);
    }

    [Fact]
    public async Task CalculateBackoffDelayAsync_SecondRetry_ReturnsDoubleBase()
    {
        // 2^1 = 2 * base
        var result = await _sut.CalculateBackoffDelayAsync(1, TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(20), result);
    }

    [Fact]
    public async Task CalculateBackoffDelayAsync_ThirdRetry_Returns4xBase()
    {
        // 2^2 = 4 * base
        var result = await _sut.CalculateBackoffDelayAsync(2, TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(40), result);
    }

    #endregion

    #region CalculateRetryTimeAsync

    [Fact]
    public async Task CalculateRetryTimeAsync_FirstAttempt_AddsOneDelayInterval()
    {
        var job = CreateJob(retryDelayMinutes: 5);
        var before = DateTime.UtcNow;

        var result = await _sut.CalculateRetryTimeAsync(job, 1);

        // Should be UtcNow + 5*1 = 5 minutes from now (approximately)
        var lowerBound = before.AddMinutes(4);
        var upperBound = DateTime.UtcNow.AddMinutes(6);
        Assert.True(result >= lowerBound,
            $"Expected retry time >= {lowerBound:O} (4 min after start), but got {result:O}");
        Assert.True(result <= upperBound,
            $"Expected retry time <= {upperBound:O} (6 min after now), but got {result:O}");
    }

    [Fact]
    public async Task CalculateRetryTimeAsync_ThirdAttempt_AddsThreeDelayIntervals()
    {
        var job = CreateJob(retryDelayMinutes: 5);
        var before = DateTime.UtcNow;

        var result = await _sut.CalculateRetryTimeAsync(job, 3);

        // Should be UtcNow + 5*3 = 15 minutes from now (approximately)
        var lowerBound = before.AddMinutes(14);
        var upperBound = DateTime.UtcNow.AddMinutes(16);
        Assert.True(result >= lowerBound,
            $"Expected retry time >= {lowerBound:O} (14 min after start), but got {result:O}");
        Assert.True(result <= upperBound,
            $"Expected retry time <= {upperBound:O} (16 min after now), but got {result:O}");
    }

    #endregion

    #region CalculateHourlyDistributionAsync

    [Fact]
    public async Task CalculateHourlyDistributionAsync_Returns24Hours()
    {
        var distribution = await _sut.CalculateHourlyDistributionAsync(Array.Empty<ScheduledJob>());
        Assert.Equal(24, distribution.Count);
        Assert.All(distribution.Values, v => Assert.Equal(0, v));
    }

    [Fact]
    public async Task CalculateHourlyDistributionAsync_CountsJobsPerHour()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, scheduledTime: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 2, scheduledTime: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc)),
            CreateJob(id: 3, scheduledTime: new DateTime(2025, 6, 1, 14, 0, 0, DateTimeKind.Utc))
        };

        var distribution = await _sut.CalculateHourlyDistributionAsync(jobs);

        Assert.Equal(2, distribution[10]);
        Assert.Equal(1, distribution[14]);
        Assert.Equal(0, distribution[0]);
    }

    #endregion

    #region CalculateDailyDistributionAsync

    [Fact]
    public async Task CalculateDailyDistributionAsync_Returns7Days()
    {
        var distribution = await _sut.CalculateDailyDistributionAsync(Array.Empty<ScheduledJob>());
        Assert.Equal(7, distribution.Count);
        Assert.All(distribution.Values, v => Assert.Equal(0, v));
    }

    [Fact]
    public async Task CalculateDailyDistributionAsync_CountsJobsPerDay()
    {
        // June 1 2025 is Sunday, June 2 is Monday
        var jobs = new[]
        {
            CreateJob(id: 1, scheduledTime: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc)),  // Sunday
            CreateJob(id: 2, scheduledTime: new DateTime(2025, 6, 2, 10, 0, 0, DateTimeKind.Utc)),  // Monday
            CreateJob(id: 3, scheduledTime: new DateTime(2025, 6, 2, 14, 0, 0, DateTimeKind.Utc))   // Monday
        };

        var distribution = await _sut.CalculateDailyDistributionAsync(jobs);

        Assert.Equal(1, distribution[DayOfWeek.Sunday]);
        Assert.Equal(2, distribution[DayOfWeek.Monday]);
        Assert.Equal(0, distribution[DayOfWeek.Tuesday]);
    }

    #endregion

    #region CalculatePriorityDistributionAsync

    [Fact]
    public async Task CalculatePriorityDistributionAsync_CountsPerPriority()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, priority: JobPriority.High),
            CreateJob(id: 2, priority: JobPriority.High),
            CreateJob(id: 3, priority: JobPriority.Low),
            CreateJob(id: 4, priority: JobPriority.Critical)
        };

        var distribution = await _sut.CalculatePriorityDistributionAsync(jobs);

        Assert.Equal(2, distribution[JobPriority.High]);
        Assert.Equal(1, distribution[JobPriority.Low]);
        Assert.Equal(1, distribution[JobPriority.Critical]);
        Assert.Equal(0, distribution[JobPriority.Normal]);
    }

    #endregion

    #region CalculateJobSuccessRateAsync

    [Fact]
    public async Task CalculateJobSuccessRateAsync_JobWithTotalExecutions_ReturnsStoredRate()
    {
        // When TotalExecutions > 0, returns SuccessRate property
        var job = CreateJob(totalExecutions: 10, totalSuccessfulExecutions: 8);

        var rate = await _sut.CalculateJobSuccessRateAsync(job, Array.Empty<ScheduledJobExecution>());

        // SuccessRate = 8/10 = 0.8 which is returned directly
        Assert.Equal(job.SuccessRate, rate);
    }

    [Fact]
    public async Task CalculateJobSuccessRateAsync_NoExecutions_Returns100()
    {
        var job = CreateJob(totalExecutions: 0);

        var rate = await _sut.CalculateJobSuccessRateAsync(job, Array.Empty<ScheduledJobExecution>());

        Assert.Equal(100.0, rate);
    }

    #endregion

    #region AssessScheduleHealthAsync

    [Fact]
    public async Task AssessScheduleHealthAsync_EmptyJobs_ReturnsExcellent()
    {
        var result = await _sut.AssessScheduleHealthAsync(
            Array.Empty<ScheduledJob>(), Array.Empty<ScheduleConflict>());
        Assert.Equal(ScheduleHealthStatus.Excellent, result);
    }

    [Fact]
    public async Task AssessScheduleHealthAsync_HighFailureRate_ReturnsCritical()
    {
        // >30% failure rate => Critical
        var jobs = Enumerable.Range(1, 10).Select(i =>
            CreateJob(id: i, status: i <= 4 ? JobStatus.Failed : JobStatus.Completed)).ToList();

        var result = await _sut.AssessScheduleHealthAsync(jobs, Array.Empty<ScheduleConflict>());

        Assert.Equal(ScheduleHealthStatus.Critical, result);
    }

    [Fact]
    public async Task AssessScheduleHealthAsync_AllHealthy_ReturnsExcellent()
    {
        var jobs = Enumerable.Range(1, 10).Select(i =>
            CreateJob(id: i, status: JobStatus.Completed)).ToList();

        var result = await _sut.AssessScheduleHealthAsync(jobs, Array.Empty<ScheduleConflict>());

        Assert.Equal(ScheduleHealthStatus.Excellent, result);
    }

    #endregion

    #region ValidateTemplateConfigurationAsync

    [Fact]
    public async Task ValidateTemplateConfigurationAsync_ValidTemplate_ReturnsTrue()
    {
        var template = new ScheduleTemplate
        {
            Name = "Daily Scraper",
            DefaultDurationMinutes = 60,
            DefaultMaxRetries = 3,
            DefaultRetryDelayMinutes = 5,
            DefaultCronExpression = "0 0 * * *"
        };

        var result = await _sut.ValidateTemplateConfigurationAsync(template);
        Assert.True(result, "Template with name, positive defaults, and a valid cron should validate");
    }

    [Fact]
    public async Task ValidateTemplateConfigurationAsync_EmptyName_ReturnsFalse()
    {
        var template = new ScheduleTemplate
        {
            Name = "",
            DefaultDurationMinutes = 60,
            DefaultMaxRetries = 3,
            DefaultRetryDelayMinutes = 5
        };

        var result = await _sut.ValidateTemplateConfigurationAsync(template);
        Assert.False(result, "Template with empty Name should fail validation");
    }

    [Fact]
    public async Task ValidateTemplateConfigurationAsync_ZeroDuration_ReturnsFalse()
    {
        var template = new ScheduleTemplate
        {
            Name = "Test",
            DefaultDurationMinutes = 0,
            DefaultMaxRetries = 3,
            DefaultRetryDelayMinutes = 5
        };

        var result = await _sut.ValidateTemplateConfigurationAsync(template);
        Assert.False(result, "Template with zero DefaultDurationMinutes should fail validation");
    }

    [Fact]
    public async Task ValidateTemplateConfigurationAsync_InvalidCron_ReturnsFalse()
    {
        var template = new ScheduleTemplate
        {
            Name = "Test",
            DefaultDurationMinutes = 60,
            DefaultMaxRetries = 3,
            DefaultRetryDelayMinutes = 5,
            DefaultCronExpression = "bad cron"
        };

        var result = await _sut.ValidateTemplateConfigurationAsync(template);
        Assert.False(result, "Template with malformed DefaultCronExpression should fail validation");
    }

    #endregion

    #region ValidateJobConfigurationAsync

    [Fact]
    public async Task ValidateJobConfigurationAsync_ValidJob_ReturnsTrue()
    {
        var job = CreateJob(jobName: "My Job",
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        var result = await _sut.ValidateJobConfigurationAsync(job);
        Assert.True(result, "Job with name and end-after-start should validate");
    }

    [Fact]
    public async Task ValidateJobConfigurationAsync_EmptyName_ReturnsFalse()
    {
        var job = CreateJob(jobName: "",
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        var result = await _sut.ValidateJobConfigurationAsync(job);
        Assert.False(result, "Job with empty JobName should fail validation");
    }

    [Fact]
    public async Task ValidateJobConfigurationAsync_EndBeforeStart_ReturnsFalse()
    {
        var job = CreateJob(jobName: "Test",
            start: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc));

        var result = await _sut.ValidateJobConfigurationAsync(job);
        Assert.False(result, "Job with EndTime before StartTime should fail validation");
    }

    #endregion

    #region CalculateRetrySuccessProbabilityAsync

    [Fact]
    public async Task CalculateRetrySuccessProbabilityAsync_NoRetries_ReturnsHigh()
    {
        var job = CreateJob(retryCount: 0);
        var result = await _sut.CalculateRetrySuccessProbabilityAsync(job, Array.Empty<ScheduledJobExecution>());
        // 1.0 - (0 * 0.2) = 1.0
        Assert.Equal(1.0, result);
    }

    [Fact]
    public async Task CalculateRetrySuccessProbabilityAsync_ManyRetries_ReturnsMinimum()
    {
        var job = CreateJob(retryCount: 10);
        var result = await _sut.CalculateRetrySuccessProbabilityAsync(job, Array.Empty<ScheduledJobExecution>());
        // Max(0.1, 1.0 - (10 * 0.2)) = Max(0.1, -1.0) = 0.1
        Assert.Equal(0.1, result);
    }

    #endregion

    #region ShouldTriggerScheduleAlertAsync

    [Fact]
    public async Task ShouldTriggerScheduleAlertAsync_CriticalConflicts_ReturnsTrue()
    {
        var jobs = Array.Empty<ScheduledJob>();
        var conflicts = new[]
        {
            new ScheduleConflict { Severity = ConflictSeverity.Critical }
        };

        var result = await _sut.ShouldTriggerScheduleAlertAsync(jobs, conflicts);
        Assert.True(result, "A critical-severity conflict should always trigger a schedule alert");
    }

    [Fact]
    public async Task ShouldTriggerScheduleAlertAsync_NoProblems_ReturnsFalse()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, status: JobStatus.Completed)
        };
        var conflicts = Array.Empty<ScheduleConflict>();

        var result = await _sut.ShouldTriggerScheduleAlertAsync(jobs, conflicts);
        Assert.False(result, "No conflicts and no failures should not trigger a schedule alert");
    }

    [Fact]
    public async Task ShouldTriggerScheduleAlertAsync_ManyFailedJobs_ReturnsTrue()
    {
        // > 5 failed jobs triggers alert
        var jobs = Enumerable.Range(1, 6).Select(i =>
            CreateJob(id: i, status: JobStatus.Failed)).ToArray();

        var result = await _sut.ShouldTriggerScheduleAlertAsync(jobs, Array.Empty<ScheduleConflict>());
        Assert.True(result, "6 failed jobs should exceed the 5-failure alert threshold");
    }

    #endregion

    #region CalculateScheduleStatisticsAsync

    [Fact]
    public async Task CalculateScheduleStatisticsAsync_MixedJobs_ReturnsCorrectCounts()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, status: JobStatus.Running),
            CreateJob(id: 2, status: JobStatus.Completed),
            CreateJob(id: 3, status: JobStatus.Failed),
            CreateJob(id: 4, status: JobStatus.Scheduled, isRecurring: true, cronExpression: "0 0 * * *")
        };

        var stats = await _sut.CalculateScheduleStatisticsAsync(jobs);

        Assert.Equal(4, stats.TotalJobs);
        Assert.Equal(2, stats.ActiveJobs); // Running + Scheduled
        Assert.Equal(1, stats.CompletedJobs);
        Assert.Equal(1, stats.FailedJobs);
        Assert.Equal(1, stats.RecurringJobs);
    }

    #endregion

    #region CalculateSystemCapacityUtilizationAsync

    [Fact]
    public async Task CalculateSystemCapacityUtilizationAsync_NoJobs_ReturnsZero()
    {
        var from = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2025, 6, 2, 0, 0, 0, DateTimeKind.Utc);

        var result = await _sut.CalculateSystemCapacityUtilizationAsync(Array.Empty<ScheduledJob>(), from, to);
        Assert.Equal(0.0, result);
    }

    [Fact]
    public async Task CalculateSystemCapacityUtilizationAsync_JobsInRange_CalculatesCorrectly()
    {
        var from = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc); // 720 minutes
        var jobs = new[]
        {
            CreateJob(id: 1, scheduledTime: new DateTime(2025, 6, 1, 2, 0, 0, DateTimeKind.Utc), estimatedDurationMinutes: 60),
            CreateJob(id: 2, scheduledTime: new DateTime(2025, 6, 1, 5, 0, 0, DateTimeKind.Utc), estimatedDurationMinutes: 60)
        };

        var result = await _sut.CalculateSystemCapacityUtilizationAsync(jobs, from, to);

        // 120 min scheduled / 720 min available * 100 = 16.67%
        Assert.InRange(result, 16.0, 17.0);
    }

    #endregion

    #region HasSufficientResourceCapacityAsync

    [Fact]
    public async Task HasSufficientResourceCapacityAsync_NoRunningJobs_ReturnsTrue()
    {
        var job = CreateJob(id: 1, scraperConfigurationId: 1);
        var running = Array.Empty<ScheduledJob>();

        var result = await _sut.HasSufficientResourceCapacityAsync(job, running);
        Assert.True(result);
    }

    [Fact]
    public async Task HasSufficientResourceCapacityAsync_TooManySameScraperRunning_ReturnsFalse()
    {
        var job = CreateJob(id: 10, scraperConfigurationId: 1,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));

        // 3 running jobs for same scraper (max is 3)
        var running = Enumerable.Range(1, 3).Select(i =>
            CreateJob(id: i, scraperConfigurationId: 1, status: JobStatus.Running,
                start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc))).ToArray();

        var result = await _sut.HasSufficientResourceCapacityAsync(job, running);
        Assert.False(result);
    }

    #endregion

    #region CalculateOptimalJobSpacingAsync

    [Fact]
    public async Task CalculateOptimalJobSpacingAsync_LessThanTwoJobs_ReturnsDefault30Min()
    {
        var existingJobs = new[]
        {
            CreateJob(id: 1, scraperConfigurationId: 1)
        };

        var result = await _sut.CalculateOptimalJobSpacingAsync(1, existingJobs);
        Assert.Equal(TimeSpan.FromMinutes(30), result);
    }

    [Fact]
    public async Task CalculateOptimalJobSpacingAsync_MultipleJobs_ReturnsMedianSpacing()
    {
        var existingJobs = new[]
        {
            CreateJob(id: 1, scraperConfigurationId: 1,
                scheduledTime: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 2, scraperConfigurationId: 1,
                scheduledTime: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
                start: new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 13, 0, 0, DateTimeKind.Utc)),
            CreateJob(id: 3, scraperConfigurationId: 1,
                scheduledTime: new DateTime(2025, 6, 1, 15, 0, 0, DateTimeKind.Utc),
                start: new DateTime(2025, 6, 1, 15, 0, 0, DateTimeKind.Utc),
                end: new DateTime(2025, 6, 1, 16, 0, 0, DateTimeKind.Utc))
        };

        var result = await _sut.CalculateOptimalJobSpacingAsync(1, existingJobs);

        // Gaps: job1 end 11:00 -> job2 start 12:00 = 60 min, job2 end 13:00 -> job3 start 15:00 = 120 min
        // Sorted: [60, 120] -> median index = 1 -> 120 min
        Assert.Equal(TimeSpan.FromMinutes(120), result);
    }

    #endregion

    #region PredictJobFailureProbabilityAsync

    [Fact]
    public async Task PredictJobFailureProbabilityAsync_NoHistory_ReturnsLowProbability()
    {
        var job = CreateJob(id: 1);
        var result = await _sut.PredictJobFailureProbabilityAsync(job, Array.Empty<ScheduledJobExecution>());
        Assert.Equal(0.1, result);
    }

    [Fact]
    public async Task PredictJobFailureProbabilityAsync_AllFailed_ReturnsHighProbability()
    {
        var job = CreateJob(id: 1);
        var executions = Enumerable.Range(1, 5).Select(i =>
            CreateExecution(id: i, scheduledJobId: 1, status: JobStatus.Failed)).ToList();

        var result = await _sut.PredictJobFailureProbabilityAsync(job, executions);

        Assert.True(result >= 0.9, $"Expected >= 0.9 but got {result}");
    }

    #endregion

    #region DetectStaleJobsAsync

    [Fact]
    public async Task DetectStaleJobsAsync_RunningJobsOlderThanThreshold_ReturnsThem()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, status: JobStatus.Running),
            CreateJob(id: 2, status: JobStatus.Completed)
        };
        // Make the running job look old
        jobs[0].LastModifiedDate = DateTime.UtcNow.AddHours(-5);
        jobs[1].LastModifiedDate = DateTime.UtcNow.AddHours(-5);

        var stale = (await _sut.DetectStaleJobsAsync(jobs, TimeSpan.FromHours(2))).ToList();

        // Only the Running job with an old LastModifiedDate is stale; the Completed
        // job is excluded even though its LastModifiedDate is identically old.
        var staleJob = Assert.Single(stale);
        Assert.Equal(1, staleJob.Id);
        Assert.Equal(JobStatus.Running, staleJob.Status);
    }

    #endregion

    #region GenerateConflictResolutionSuggestionsAsync

    [Fact]
    public async Task GenerateConflictResolutionSuggestionsAsync_ResourceConflict_Returns4Suggestions()
    {
        var conflict = new ScheduleConflict { Type = ConflictType.ResourceConflict };
        var suggestions = (await _sut.GenerateConflictResolutionSuggestionsAsync(conflict)).ToList();
        Assert.Equal(4, suggestions.Count);
        Assert.Contains(suggestions, s => s.Contains("Reschedule"));
        Assert.All(suggestions, s => Assert.False(string.IsNullOrWhiteSpace(s), "Suggestion text should not be blank"));
    }

    [Fact]
    public async Task GenerateConflictResolutionSuggestionsAsync_TimeOverlap_Returns3Suggestions()
    {
        var conflict = new ScheduleConflict { Type = ConflictType.TimeOverlap };
        var suggestions = (await _sut.GenerateConflictResolutionSuggestionsAsync(conflict)).ToList();
        Assert.Equal(3, suggestions.Count);
        Assert.All(suggestions, s => Assert.False(string.IsNullOrWhiteSpace(s), "Suggestion text should not be blank"));
    }

    [Fact]
    public async Task GenerateConflictResolutionSuggestionsAsync_DependencyConflict_Returns3Suggestions()
    {
        var conflict = new ScheduleConflict { Type = ConflictType.DependencyConflict };
        var suggestions = (await _sut.GenerateConflictResolutionSuggestionsAsync(conflict)).ToList();
        Assert.Equal(3, suggestions.Count);
        Assert.Contains(suggestions, s => s.Contains("dependency"));
    }

    #endregion

    #region AutoResolveConflictAsync

    [Fact]
    public async Task AutoResolveConflictAsync_CanAutoResolve_ReturnsResolutionMessage()
    {
        // TimeOverlap + Minor severity can be auto-resolved
        var job1 = CreateJob(id: 1, jobName: "Job A", priority: JobPriority.High,
            start: new DateTime(2025, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 0, 0, DateTimeKind.Utc));
        var job2 = CreateJob(id: 2, jobName: "Job B", priority: JobPriority.Normal,
            start: new DateTime(2025, 6, 1, 10, 30, 0, DateTimeKind.Utc),
            end: new DateTime(2025, 6, 1, 11, 30, 0, DateTimeKind.Utc));

        var conflict = new ScheduleConflict
        {
            Type = ConflictType.TimeOverlap,
            Severity = ConflictSeverity.Minor,
            PrimaryJobId = 1,
            ConflictingJobId = 2
        };

        var result = await _sut.AutoResolveConflictAsync(conflict, new[] { job1, job2 });

        Assert.Contains("Rescheduled", result);
    }

    [Fact]
    public async Task AutoResolveConflictAsync_CannotAutoResolve_ReturnsCannotMessage()
    {
        // ResourceConflict cannot be auto-resolved
        var conflict = new ScheduleConflict { Type = ConflictType.ResourceConflict, Severity = ConflictSeverity.Critical };

        var result = await _sut.AutoResolveConflictAsync(conflict, Array.Empty<ScheduledJob>());

        Assert.Contains("Cannot", result);
    }

    #endregion

    #region GetTemplateValidationErrorsAsync

    [Fact]
    public async Task GetTemplateValidationErrorsAsync_ValidTemplate_ReturnsNoErrors()
    {
        var template = new ScheduleTemplate
        {
            Name = "Valid",
            DefaultDurationMinutes = 60,
            DefaultMaxRetries = 3,
            DefaultRetryDelayMinutes = 5
        };

        var errors = (await _sut.GetTemplateValidationErrorsAsync(template)).ToList();
        Assert.Empty(errors);
    }

    [Fact]
    public async Task GetTemplateValidationErrorsAsync_MultipleIssues_ReturnsAllErrors()
    {
        var template = new ScheduleTemplate
        {
            Name = "",
            DefaultDurationMinutes = -1,
            DefaultMaxRetries = 15,
            DefaultRetryDelayMinutes = -5,
            DefaultCronExpression = "invalid"
        };

        var errors = (await _sut.GetTemplateValidationErrorsAsync(template)).ToList();

        Assert.True(errors.Count >= 4, $"Expected >= 4 errors but got {errors.Count}");
        Assert.Contains(errors, e => e.Contains("name"));
        Assert.Contains(errors, e => e.Contains("Duration"));
        Assert.Contains(errors, e => e.Contains("cron", StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region CalculatePerformanceMetricsAsync

    [Fact]
    public async Task CalculatePerformanceMetricsAsync_EmptyJobs_ReturnsDefaults()
    {
        var metrics = await _sut.CalculatePerformanceMetricsAsync(
            Array.Empty<ScheduledJob>(), Array.Empty<ScheduledJobExecution>());

        Assert.Equal(0.0, metrics["TotalJobs"]);
        Assert.Equal(100.0, metrics["OverallSuccessRate"]);
    }

    [Fact]
    public async Task CalculatePerformanceMetricsAsync_WithJobsAndExecutions_CalculatesCorrectly()
    {
        var jobs = new[]
        {
            CreateJob(id: 1, status: JobStatus.Completed, totalExecutions: 10, totalSuccessfulExecutions: 8),
            CreateJob(id: 2, status: JobStatus.Failed, totalExecutions: 5, totalSuccessfulExecutions: 2)
        };
        var executions = new[]
        {
            CreateExecution(id: 1, scheduledJobId: 1, status: JobStatus.Completed, durationSeconds: 100),
            CreateExecution(id: 2, scheduledJobId: 2, status: JobStatus.Completed, durationSeconds: 200)
        };

        var metrics = await _sut.CalculatePerformanceMetricsAsync(jobs, executions);

        Assert.Equal(2.0, metrics["TotalJobs"]);
        Assert.Equal(1.0, metrics["CompletedJobs"]);
        Assert.Equal(1.0, metrics["FailedJobs"]);
        // OverallSuccessRate: (8+2) / (10+5) * 100 = 66.67
        Assert.InRange(metrics["OverallSuccessRate"], 66.0, 67.0);
        Assert.Equal(150.0, metrics["AverageExecutionTime"]);
    }

    #endregion
}
