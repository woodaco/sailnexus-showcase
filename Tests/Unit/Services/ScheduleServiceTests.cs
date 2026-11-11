using Hangfire;
using Moq;
using SailNexus.DTOs.Scheduling;
using SailNexus.Jobs;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Scheduling;
using SailNexus.Services.Scheduling.BackgroundJobs;
using System.Linq.Expressions;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// Tests for the pure ScheduleService that handles Hangfire scheduling operations.
/// Note: After IDesign refactoring, ScheduleService no longer has DbContext -
/// it only interacts with Hangfire for scheduling operations.
/// Database CRUD operations are now handled by ScheduleManager.
/// </summary>
public class ScheduleServiceTests : TestBase, IDisposable
{
    private readonly Mock<ILogger<ScheduleService>> _mockLogger;
    private readonly Mock<IBackgroundJobEnqueuer> _mockBackgroundJobEnqueuer;
    private readonly Mock<IBackgroundJobCanceller> _mockBackgroundJobCanceller;
    private readonly Mock<IBackgroundJobClient> _mockBackgroundJobClient;
    private readonly ScheduleService _sut;

    public ScheduleServiceTests()
    {
        _mockLogger = CreateMockLogger<ScheduleService>();
        _mockBackgroundJobEnqueuer = new Mock<IBackgroundJobEnqueuer>();
        _mockBackgroundJobCanceller = new Mock<IBackgroundJobCanceller>();
        _mockBackgroundJobClient = new Mock<IBackgroundJobClient>();

        _sut = new ScheduleService(
            _mockLogger.Object,
            _mockBackgroundJobEnqueuer.Object,
            _mockBackgroundJobCanceller.Object,
            _mockBackgroundJobClient.Object);
    }

    public new void Dispose()
    {
        base.Dispose();
    }

    #region ScheduleJobAsync Tests

    [Fact]
    public async Task ScheduleJobAsync_FutureStartTime_SchedulesWithHangfire()
    {
        var jobId = 1;
        var startTime = DateTime.UtcNow.AddHours(2);
        var hangfireJobId = "test-hangfire-id";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.ScheduleJobAsync(jobId, startTime);

        Assert.True(result, "ScheduleJobAsync should return true when the underlying Hangfire ScheduleJobAsync call succeeds for a future start time");
        _mockBackgroundJobEnqueuer.Verify(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
            It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
            It.IsAny<TimeSpan>()), Times.Once);
    }

    [Fact]
    public async Task ScheduleJobAsync_PastStartTime_TriggersImmediateExecution()
    {
        var jobId = 1;
        var startTime = DateTime.UtcNow.AddHours(-1); // In the past
        var hangfireJobId = "immediate-job-id";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.ScheduleJobAsync(jobId, startTime);

        Assert.True(result, "ScheduleJobAsync with a past start time should immediately enqueue the job and return true");
        _mockBackgroundJobEnqueuer.Verify(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
            It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()), Times.Once);
    }

    [Fact]
    public async Task ScheduleJobAsync_HangfireFailure_ReturnsFalse()
    {
        var jobId = 1;
        var startTime = DateTime.UtcNow.AddHours(2);

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(string.Empty); // Empty string indicates failure

        var result = await _sut.ScheduleJobAsync(jobId, startTime);

        Assert.False(result);
    }

    [Fact]
    public async Task ScheduleJobAsync_ExceptionThrown_ReturnsFalse()
    {
        var jobId = 1;
        var startTime = DateTime.UtcNow.AddHours(2);

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<TimeSpan>()))
            .ThrowsAsync(new Exception("Hangfire error"));

        var result = await _sut.ScheduleJobAsync(jobId, startTime);

        Assert.False(result);
    }

    #endregion

    #region RescheduleJobAsync Tests

    [Fact]
    public async Task RescheduleJobAsync_ValidJob_ReturnsScheduledDto()
    {
        var jobId = 1;
        var newScheduleTime = DateTime.UtcNow.AddHours(3);
        var hangfireJobId = "new-hangfire-id";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.RescheduleJobAsync(jobId, newScheduleTime);

        Assert.NotNull(result);
        Assert.Equal(jobId, result.Id);
        Assert.Equal(newScheduleTime, result.ScheduledTime);
        Assert.Equal(JobStatus.Scheduled, result.JobStatus);
    }

    [Fact]
    public async Task RescheduleJobAsync_SchedulingFails_ReturnsFailedDto()
    {
        var jobId = 1;
        var newScheduleTime = DateTime.UtcNow.AddHours(3);

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(string.Empty); // Indicates failure

        var result = await _sut.RescheduleJobAsync(jobId, newScheduleTime);

        Assert.NotNull(result);
        Assert.Equal(JobStatus.Failed, result.JobStatus);
    }

    [Fact]
    public async Task RescheduleJobAsync_ExceptionThrown_ReturnsFailedDto()
    {
        var jobId = 1;
        var newScheduleTime = DateTime.UtcNow.AddHours(3);

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("Cancel error"));

        var result = await _sut.RescheduleJobAsync(jobId, newScheduleTime);

        Assert.NotNull(result);
        Assert.Equal(JobStatus.Failed, result.JobStatus);
    }

    #endregion

    #region CancelScheduledJobAsync Tests

    [Fact]
    public async Task CancelScheduledJobAsync_ValidHangfireJobId_ReturnsTrue()
    {
        var hangfireJobId = "hangfire-123";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(hangfireJobId))
            .ReturnsAsync(true);

        var result = await _sut.CancelScheduledJobAsync(hangfireJobId);

        Assert.True(result, $"CancelScheduledJobAsync should return true when the underlying Hangfire CancelJobAsync('{hangfireJobId}') succeeds");
        _mockBackgroundJobCanceller.Verify(x => x.CancelJobAsync(hangfireJobId), Times.Once);
    }

    [Fact]
    public async Task CancelScheduledJobAsync_NullHangfireJobId_ReturnsFalse()
    {
        var result = await _sut.CancelScheduledJobAsync((string?)null);

        Assert.False(result);
        _mockBackgroundJobCanceller.Verify(x => x.CancelJobAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CancelScheduledJobAsync_HangfireDeleteFails_ReturnsFalse()
    {
        var hangfireJobId = "hangfire-999";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ReturnsAsync(false);

        var result = await _sut.CancelScheduledJobAsync(hangfireJobId);

        Assert.False(result);
    }

    [Fact]
    public async Task CancelScheduledJobAsync_ExceptionThrown_ReturnsFalse()
    {
        var hangfireJobId = "hangfire-123";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("Cancel error"));

        var result = await _sut.CancelScheduledJobAsync(hangfireJobId);

        Assert.False(result);
    }

    #endregion

    #region PauseScheduledJobAsync Tests

    [Fact]
    public async Task PauseScheduledJobAsync_ValidHangfireJobId_CancelsInHangfire()
    {
        var hangfireJobId = "hangfire-123";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(hangfireJobId))
            .ReturnsAsync(true);

        var result = await _sut.PauseScheduledJobAsync(hangfireJobId);

        Assert.True(result, $"PauseScheduledJobAsync should return true when the Hangfire CancelJobAsync('{hangfireJobId}') call succeeds (pause is implemented as cancel)");
        _mockBackgroundJobCanceller.Verify(x => x.CancelJobAsync(hangfireJobId), Times.Once);
    }

    [Fact]
    public async Task PauseScheduledJobAsync_ExceptionThrown_ReturnsFalse()
    {
        var hangfireJobId = "hangfire-123";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelJobAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("Pause error"));

        var result = await _sut.PauseScheduledJobAsync(hangfireJobId);

        Assert.False(result);
    }

    #endregion

    #region ResumeScheduledJobAsync Tests

    [Fact]
    public async Task ResumeScheduledJobAsync_ValidJob_TriggersImmediateExecution()
    {
        var jobId = 1;
        var hangfireJobId = "resumed-job-id";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.ResumeScheduledJobAsync(jobId);

        Assert.True(result, $"ResumeScheduledJobAsync should return true after successfully enqueuing the resumed job (jobId={jobId}, hangfireJobId='{hangfireJobId}')");
        _mockBackgroundJobEnqueuer.Verify(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
            It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()), Times.Once);
    }

    [Fact]
    public async Task ResumeScheduledJobAsync_ExceptionThrown_ReturnsFalse()
    {
        var jobId = 1;

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ThrowsAsync(new Exception("Resume error"));

        var result = await _sut.ResumeScheduledJobAsync(jobId);

        Assert.False(result);
    }

    #endregion

    #region ScheduleRecurringJob Tests

    [Fact]
    public async Task ScheduleRecurringJobAsync_ValidCronExpression_ReturnsJobId()
    {
        var jobId = 1;
        var cronExpression = "0 0 * * *"; // Daily at midnight
        var recurringJobId = $"recurring-job-{jobId}";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleRecurringJobAsync<ScheduledJobExecutor>(
                recurringJobId,
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                cronExpression,
                It.IsAny<TimeZoneInfo>()))
            .Returns(Task.FromResult(recurringJobId));

        var result = await _sut.ScheduleRecurringJobAsync(jobId, cronExpression);

        Assert.Equal(recurringJobId, result);
    }

    [Fact]
    public async Task ScheduleRecurringJobAsync_InvalidCronExpression_ReturnsEmptyString()
    {
        var jobId = 1;
        var invalidCron = "invalid cron expression";

        var result = await _sut.ScheduleRecurringJobAsync(jobId, invalidCron);

        Assert.Empty(result);
        _mockBackgroundJobEnqueuer.Verify(x => x.ScheduleRecurringJobAsync<ScheduledJobExecutor>(
            It.IsAny<string>(),
            It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
            It.IsAny<string>(),
            It.IsAny<TimeZoneInfo>()), Times.Never);
    }

    [Fact]
    public async Task ScheduleRecurringJobAsync_WithTimeZone_UsesSpecifiedTimeZone()
    {
        var jobId = 1;
        var cronExpression = "0 0 * * *";
        var timeZone = "UTC";
        var recurringJobId = $"recurring-job-{jobId}";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleRecurringJobAsync<ScheduledJobExecutor>(
                recurringJobId,
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                cronExpression,
                It.Is<TimeZoneInfo>(tz => tz.Id == "UTC")))
            .Returns(Task.FromResult(recurringJobId));

        var result = await _sut.ScheduleRecurringJobAsync(jobId, cronExpression, timeZone);

        Assert.Equal(recurringJobId, result);
    }

    [Fact]
    public async Task ScheduleRecurringJobAsync_ExceptionThrown_ReturnsEmptyString()
    {
        var jobId = 1;
        var cronExpression = "0 0 * * *";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.ScheduleRecurringJobAsync<ScheduledJobExecutor>(
                It.IsAny<string>(),
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>(),
                It.IsAny<string>(),
                It.IsAny<TimeZoneInfo>()))
            .Throws(new Exception("Recurring job error"));

        var result = await _sut.ScheduleRecurringJobAsync(jobId, cronExpression);

        Assert.Empty(result);
    }

    #endregion

    #region RemoveRecurringJob Tests

    [Fact]
    public async Task RemoveRecurringJobAsync_ValidJob_CancelsRecurringJob()
    {
        var jobId = 1;
        var recurringJobId = $"recurring-job-{jobId}";

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelRecurringJobAsync(recurringJobId))
            .ReturnsAsync(true);

        await _sut.RemoveRecurringJobAsync(jobId);

        _mockBackgroundJobCanceller.Verify(x => x.CancelRecurringJobAsync(recurringJobId), Times.Once);
    }

    [Fact]
    public async Task RemoveRecurringJobAsync_ExceptionThrown_DoesNotThrow()
    {
        var jobId = 1;

        _mockBackgroundJobCanceller
            .Setup(x => x.CancelRecurringJobAsync(It.IsAny<string>()))
            .Throws(new Exception("Remove error"));

        // Act & Assert (should not throw)
        var exception = await Record.ExceptionAsync(() => _sut.RemoveRecurringJobAsync(jobId));
        Assert.Null(exception);
    }

    #endregion

    #region ValidateCronExpression Tests

    [Theory]
    [InlineData("0 0 * * *", true)]        // Daily at midnight
    [InlineData("*/5 * * * *", true)]      // Every 5 minutes
    [InlineData("0 9 * * 1-5", true)]      // 9 AM on weekdays
    [InlineData("0 0 1 * *", true)]        // First day of month
    [InlineData("invalid", false)]         // Invalid expression
    [InlineData("", false)]                // Empty
    [InlineData(null, false)]              // Null
    [InlineData("a b c d e", false)]       // Invalid format
    [InlineData("60 * * * *", false)]      // Invalid minute (out of range)
    public void ValidateCronExpression_ReturnsExpectedResult(string? cronExpression, bool expectedResult)
    {
        var result = _sut.ValidateCronExpression(cronExpression!);

        Assert.Equal(expectedResult, result);
    }

    #endregion

    #region GetNextOccurrences Tests

    [Fact]
    public void GetNextOccurrences_ValidCronExpression_ReturnsCorrectCount()
    {
        var cronExpression = "0 0 * * *"; // Daily at midnight
        var count = 5;

        var result = _sut.GetNextOccurrences(cronExpression, count);

        var occurrences = result.ToList();
        Assert.Equal(count, occurrences.Count);
    }

    [Fact]
    public void GetNextOccurrences_ValidCronExpression_ReturnsChronologicalOrder()
    {
        var cronExpression = "*/5 * * * *"; // Every 5 minutes
        var count = 10;

        var result = _sut.GetNextOccurrences(cronExpression, count).ToList();

        Assert.Equal(result.OrderBy(d => d).ToList(), result);
        Assert.Equal(result.Distinct().Count(), result.Count);
    }

    [Fact]
    public void GetNextOccurrences_WithStartFrom_StartsFromSpecifiedDate()
    {
        var cronExpression = "0 0 * * *"; // Daily at midnight
        var count = 3;
        var startFrom = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var result = _sut.GetNextOccurrences(cronExpression, count, startFrom).ToList();

        Assert.All(result, d => Assert.InRange(d, startFrom.AddTicks(1), DateTime.MaxValue));
    }

    [Fact]
    public void GetNextOccurrences_InvalidCronExpression_ReturnsEmpty()
    {
        var invalidCron = "invalid";

        var result = _sut.GetNextOccurrences(invalidCron, 5);

        Assert.Empty(result);
    }

    [Fact]
    public void GetNextOccurrences_EmptyExpression_ReturnsEmpty()
    {
        var result = _sut.GetNextOccurrences("", 5);

        Assert.Empty(result);
    }

    [Fact]
    public void GetNextOccurrences_NullExpression_ReturnsEmpty()
    {
        var result = _sut.GetNextOccurrences(null!, 5);

        Assert.Empty(result);
    }

    #endregion

    #region TriggerImmediateExecution Tests

    [Fact]
    public async Task TriggerImmediateExecution_ValidJob_ReturnsHangfireJobId()
    {
        var jobId = 1;
        var hangfireJobId = "immediate-job-id";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.TriggerImmediateExecution(jobId);

        Assert.Equal(hangfireJobId, result);
        _mockBackgroundJobEnqueuer.Verify(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
            It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()), Times.Once);
    }

    [Fact]
    public async Task TriggerImmediateExecution_WithExecutionId_ReturnsHangfireJobId()
    {
        var jobId = 1;
        var executionId = 42;
        var hangfireJobId = "immediate-job-id";

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ReturnsAsync(hangfireJobId);

        var result = await _sut.TriggerImmediateExecution(jobId, executionId);

        Assert.Equal(hangfireJobId, result);
    }

    [Fact]
    public async Task TriggerImmediateExecution_HangfireReturnsEmpty_ReturnsNull()
    {
        var jobId = 1;

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ReturnsAsync(string.Empty);

        var result = await _sut.TriggerImmediateExecution(jobId);

        Assert.Null(result);
    }

    [Fact]
    public async Task TriggerImmediateExecution_ExceptionThrown_ReturnsNull()
    {
        var jobId = 1;

        _mockBackgroundJobEnqueuer
            .Setup(x => x.EnqueueJobAsync<ScheduledJobExecutor>(
                It.IsAny<Expression<Func<ScheduledJobExecutor, Task>>>()))
            .ThrowsAsync(new Exception("Enqueue error"));

        var result = await _sut.TriggerImmediateExecution(jobId);

        Assert.Null(result);
    }

    #endregion
}
