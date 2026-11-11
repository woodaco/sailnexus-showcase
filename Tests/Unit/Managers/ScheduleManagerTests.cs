using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Managers.Concrete.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Scheduling;
using System.Security.Claims;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Integration-style tests for the narrow schedule managers (T-0688
/// god-class split — formerly <c>ScheduleManagerTests</c> for the single
/// god class). Every public surface that the old <c>ScheduleManager</c>
/// exposed now lives on one of the narrow managers; tests dispatch to
/// whichever manager owns the method under test. All managers share the
/// same mock <c>IScheduleRepository</c> / <c>IScheduleEngine</c> /
/// <c>IScheduleService</c> setup, so cross-manager flows (e.g. CRUD
/// validation chaining through the engine) behave as in production.
/// </summary>
public class ScheduleManagerTests : TestBase
{
    private readonly Mock<IScheduleRepository> _mockScheduleRepository;
    private readonly Mock<IScheduleEngine> _mockScheduleEngine;
    private readonly Mock<IScheduleService> _mockScheduleService;
    private readonly Mock<IHttpContextAccessor> _mockHttpContextAccessor;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<IHubContext<SchedulingHub>> _mockHubContext;

    // Narrow managers under test.
    private readonly ScheduleJobCrudManager _crud;
    private readonly ScheduleJobQueryManager _query;
    private readonly ScheduleJobExecutionManager _execution;
    private readonly ScheduleJobControlManager _control;

    public ScheduleManagerTests()
    {
        _mockScheduleRepository = new Mock<IScheduleRepository>();
        _mockScheduleEngine = new Mock<IScheduleEngine>();
        _mockScheduleService = new Mock<IScheduleService>();
        _mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
        _mockUserService = new Mock<IUserService>();
        _mockHubContext = new Mock<IHubContext<SchedulingHub>>();

        // Setup default HttpContext
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "user123") };
        var identity = new ClaimsIdentity(claims);
        var principal = new ClaimsPrincipal(identity);
        var httpContext = new DefaultHttpContext { User = principal };
        _mockHttpContextAccessor.Setup(x => x.HttpContext).Returns(httpContext);

        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _crud = new ScheduleJobCrudManager(
            _mockScheduleRepository.Object,
            _mockScheduleEngine.Object,
            _mockScheduleService.Object,
            DbContext,
            CreateMockLogger<ScheduleJobCrudManager>().Object);

        _query = new ScheduleJobQueryManager(
            _mockScheduleRepository.Object,
            CreateMockLogger<ScheduleJobQueryManager>().Object);

        _execution = new ScheduleJobExecutionManager(
            _mockScheduleRepository.Object,
            _mockScheduleEngine.Object,
            _mockScheduleService.Object,
            DbContext,
            _mockHubContext.Object,
            CreateMockLogger<ScheduleJobExecutionManager>().Object);

        _control = new ScheduleJobControlManager(
            _mockScheduleRepository.Object,
            _mockScheduleService.Object,
            _mockHubContext.Object,
            CreateMockLogger<ScheduleJobControlManager>().Object);
    }

    #region GetScrapersAsync Tests (ScheduleJobQueryManager)

    [Fact]
    public async Task GetScrapersAsync_ShouldReturnActiveScrapers()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            new() { Id = 1, Name = "Scraper 1", IsActive = true },
            new() { Id = 2, Name = "Scraper 2", IsActive = true }
        };

        _mockScheduleRepository.Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        var result = await _query.GetScrapersAsync();

        var actualCount = result.Count();
        Assert.True(actualCount == 2,
            $"GetScrapersAsync must surface all 2 active scrapers from the repository unchanged; got {actualCount}. Manager must not filter, duplicate, or re-order the repo result.");
    }

    #endregion

    #region GetScheduledJobsAsync Tests (ScheduleJobCrudManager)

    [Fact]
    public async Task GetScheduledJobsAsync_ShouldReturnAllJobs()
    {
        var jobs = new List<ScheduledJob>
        {
            CreateTestJob(1, "Job 1"),
            CreateTestJob(2, "Job 2")
        };

        _mockScheduleRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _crud.GetScheduledJobsAsync(CancellationToken.None);

        var count = result.Count();
        Assert.True(count == 2,
            $"GetScheduledJobsAsync (no filters) must return all jobs from IScheduleRepository.GetAllAsync — expected 2, got {count}.");
    }

    [Fact]
    public async Task GetScheduledJobsAsync_WithFilters_ShouldApplyFilters()
    {
        var jobs = new List<ScheduledJob>
        {
            CreateTestJob(1, "Job 1", JobStatus.Scheduled)
        };

        _mockScheduleRepository.Setup(x => x.GetJobsWithDetailsAsync(1, JobStatus.Scheduled, It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _crud.GetScheduledJobsAsync(userId: 1, status: JobStatus.Scheduled);

        var materialized = result.ToList();
        Assert.True(materialized.Count == 1,
            $"GetScheduledJobsAsync(userId=1, status=Scheduled) must route to GetJobsWithDetailsAsync and return its single matching job; got {materialized.Count}.");
    }

    #endregion

    #region GetScheduledJobAsync Tests (ScheduleJobCrudManager)

    [Fact]
    public async Task GetScheduledJobAsync_WithExistingJob_ShouldReturnJob()
    {
        var job = CreateTestJob(1, "Test Job");

        _mockScheduleRepository.Setup(x => x.GetJobWithFullDetailsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        var result = await _crud.GetScheduledJobAsync(1);

        Assert.True(result is not null,
            "GetScheduledJobAsync(1) must return the job from GetJobWithFullDetailsAsync, not null, when the repository finds it.");
        Assert.True(result!.JobName == "Test Job",
            $"GetScheduledJobAsync must surface the repository's job verbatim; expected JobName='Test Job', got '{result.JobName}'.");
    }

    [Fact]
    public async Task GetScheduledJobAsync_WithNonExistentJob_ShouldThrowArgumentException()
    {
        _mockScheduleRepository.Setup(x => x.GetJobWithFullDetailsAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJob?)null);

        await Assert.ThrowsAsync<ArgumentException>(() => _crud.GetScheduledJobAsync(999));
    }

    #endregion

    #region CreateScheduledJobAsync Tests (ScheduleJobCrudManager)

    [Fact]
    public async Task CreateScheduledJobAsync_WithValidJob_ShouldCreateJob()
    {
        var job = CreateTestJob(0, "New Job");

        _mockScheduleEngine.Setup(x => x.ValidateSchedulingConstraintsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<string>());

        _mockScheduleEngine.Setup(x => x.DetectConflictsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<ScheduleConflict>());

        _mockScheduleRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJob>());

        _mockScheduleRepository.Setup(x => x.AddAsync(job, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJob j, CancellationToken _) => { j.Id = 1; return j; });

        _mockScheduleService.Setup(x => x.ScheduleJobAsync(1, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _crud.CreateScheduledJobAsync(job);

        Assert.True(result is not null,
            "CreateScheduledJobAsync must return the persisted job (non-null) when validation and conflict checks both pass.");
        Assert.True(result!.Id == 1,
            $"CreateScheduledJobAsync must return the job with the Id assigned by AddAsync (expected 1, got {result.Id}); the manager must not overwrite the persisted Id.");
    }

    [Fact]
    public async Task CreateScheduledJobAsync_WithValidationErrors_ShouldThrowArgumentException()
    {
        var job = CreateTestJob(0, "Invalid Job");

        _mockScheduleEngine.Setup(x => x.ValidateSchedulingConstraintsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<string> { "Invalid cron expression" });

        _mockScheduleRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJob>());

        await Assert.ThrowsAsync<ArgumentException>(() => _crud.CreateScheduledJobAsync(job));
    }

    [Fact]
    public async Task CreateScheduledJobAsync_WithConflicts_ShouldThrowInvalidOperationException()
    {
        var job = CreateTestJob(0, "Conflicting Job");

        _mockScheduleEngine.Setup(x => x.ValidateSchedulingConstraintsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<string>());

        _mockScheduleEngine.Setup(x => x.DetectConflictsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<ScheduleConflict> { new() { Message = "Time conflict" } });

        _mockScheduleRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJob>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _crud.CreateScheduledJobAsync(job));
    }

    #endregion

    #region UpdateScheduledJobAsync Tests (ScheduleJobCrudManager)

    [Fact]
    public async Task UpdateScheduledJobAsync_WithValidJob_ShouldUpdate()
    {
        var job = CreateTestJob(1, "Updated Job");

        _mockScheduleRepository.Setup(x => x.ScheduledJobExistsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _mockScheduleEngine.Setup(x => x.ValidateSchedulingConstraintsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<string>());

        _mockScheduleEngine.Setup(x => x.DetectConflictsAsync(job, It.IsAny<IEnumerable<ScheduledJob>>()))
            .ReturnsAsync(new List<ScheduleConflict>());

        _mockScheduleRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJob>());

        _mockScheduleRepository.Setup(x => x.UpdateAsync(job, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        _mockScheduleService.Setup(x => x.RescheduleJobAsync(1, It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScheduledJobDto { Id = 1, JobName = "Updated Job", Status = "Scheduled" });

        await _crud.UpdateScheduledJobAsync(1, job);

        _mockScheduleRepository.Verify(x => x.UpdateAsync(job, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateScheduledJobAsync_WithMismatchedId_ShouldThrowArgumentException()
    {
        var job = CreateTestJob(2, "Mismatched Job");

        await Assert.ThrowsAsync<ArgumentException>(() => _crud.UpdateScheduledJobAsync(1, job));
    }

    [Fact]
    public async Task UpdateScheduledJobAsync_WithNonExistentJob_ShouldThrowArgumentException()
    {
        var job = CreateTestJob(999, "Non-existent Job");

        _mockScheduleRepository.Setup(x => x.ScheduledJobExistsAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<ArgumentException>(() => _crud.UpdateScheduledJobAsync(999, job));
    }

    #endregion

    #region DeleteScheduledJobAsync Tests (ScheduleJobCrudManager)

    [Fact]
    public async Task DeleteScheduledJobAsync_WithExistingJob_ShouldDelete()
    {
        var job = CreateTestJob(1, "To Delete");

        _mockScheduleRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        _mockScheduleService.Setup(x => x.CancelScheduledJobAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _mockScheduleRepository.Setup(x => x.DeleteByIdAsync(1))
            .Returns(Task.CompletedTask);

        await _crud.DeleteScheduledJobAsync(1);

        _mockScheduleRepository.Verify(x => x.DeleteByIdAsync(1), Times.Once);
    }

    [Fact]
    public async Task DeleteScheduledJobAsync_WithNonExistentJob_ShouldThrowArgumentException()
    {
        _mockScheduleRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJob?)null);

        await Assert.ThrowsAsync<ArgumentException>(() => _crud.DeleteScheduledJobAsync(999));
    }

    [Fact]
    public async Task DeleteScheduledJobAsync_WithSystemJob_ShouldThrowInvalidOperationException()
    {
        var job = CreateTestJob(1, "System Job");
        job.IsSystemJob = true;

        _mockScheduleRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _crud.DeleteScheduledJobAsync(1));
    }

    #endregion

    #region GetJobExecutionsAsync Tests (ScheduleJobExecutionManager)

    [Fact]
    public async Task GetJobExecutionsAsync_ShouldReturnExecutions()
    {
        var executions = new List<ScheduledJobExecution>
        {
            CreateTestExecution(1, 1, JobStatus.Completed),
            CreateTestExecution(2, 1, JobStatus.Failed)
        };

        _mockScheduleRepository.Setup(x => x.GetJobExecutionsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(executions);

        var result = await _execution.GetJobExecutionsAsync(1);

        var count = result.Count();
        Assert.True(count == 2,
            $"GetJobExecutionsAsync(jobId=1) must return both repository-provided executions (Completed + Failed), got {count}; manager must not filter by terminal status.");
    }

    #endregion

    #region StartJobExecutionAsync Tests (ScheduleJobExecutionManager)

    [Fact]
    public async Task StartJobExecutionAsync_WithNoRunningExecution_ShouldStartExecution()
    {
        var job = CreateTestJob(1, "Test Job");
        job.ScraperConfigurationId = 1;

        _mockScheduleRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        _mockScheduleRepository.Setup(x => x.GetJobExecutionsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJobExecution>());

        _mockScheduleRepository.Setup(x => x.CreateJobExecutionAsync(It.IsAny<ScheduledJobExecution>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJobExecution e, CancellationToken _) => { e.Id = 1; return e; });

        _mockScheduleRepository.Setup(x => x.UpdateAsync(It.IsAny<ScheduledJob>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJob j, CancellationToken _) => j);

        // Mock TriggerImmediateExecution to return a Hangfire job ID
        _mockScheduleService.Setup(x => x.TriggerImmediateExecution(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync("hangfire-job-123");

        var mockClients = new Mock<IHubClients>();
        var mockClientProxy = new Mock<IClientProxy>();
        mockClients.Setup(x => x.All).Returns(mockClientProxy.Object);
        mockClients.Setup(x => x.Group(It.IsAny<string>())).Returns(mockClientProxy.Object);
        _mockHubContext.Setup(x => x.Clients).Returns(mockClients.Object);

        var result = await _execution.StartJobExecutionAsync(1);

        Assert.True(result is not null,
            "StartJobExecutionAsync must return the new execution (non-null) when no running execution exists for the job.");
        Assert.True(result!.Status == JobStatus.Running,
            $"StartJobExecutionAsync must mark the new execution as Running on dispatch; got {result.Status}. The Hangfire trigger only fires for Running executions.");
    }

    [Fact]
    public async Task StartJobExecutionAsync_WithAlreadyRunningExecution_ShouldThrowInvalidOperationException()
    {
        var job = CreateTestJob(1, "Test Job");
        var runningExecution = CreateTestExecution(1, 1, JobStatus.Running);
        runningExecution.StartedAt = DateTime.UtcNow; // Not stale

        _mockScheduleRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(job);

        _mockScheduleRepository.Setup(x => x.GetJobExecutionsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScheduledJobExecution> { runningExecution });

        await Assert.ThrowsAsync<InvalidOperationException>(() => _execution.StartJobExecutionAsync(1));
    }

    [Fact]
    public async Task StartJobExecutionAsync_WithNonExistentJob_ShouldThrowArgumentException()
    {
        _mockScheduleRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduledJob?)null);

        await Assert.ThrowsAsync<ArgumentException>(() => _execution.StartJobExecutionAsync(999));
    }

    #endregion

    #region Query Methods Tests (ScheduleJobQueryManager)

    [Fact]
    public async Task GetJobsByScraperAsync_ShouldReturnScraperJobs()
    {
        var jobs = new List<ScheduledJob> { CreateTestJob(1, "Scraper Job") };

        _mockScheduleRepository.Setup(x => x.GetJobsByScraperAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _query.GetJobsByScraperAsync(1);

        var materialized = result.ToList();
        Assert.True(materialized.Count == 1,
            $"GetJobsByScraperAsync(scraperId=1) must surface the repository's single match unchanged; got {materialized.Count}.");
    }

    [Fact]
    public async Task GetJobsByStatusAsync_ShouldReturnJobsWithStatus()
    {
        var jobs = new List<ScheduledJob> { CreateTestJob(1, "Running Job", JobStatus.Running) };

        _mockScheduleRepository.Setup(x => x.GetJobsByStatusAsync(JobStatus.Running, It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _query.GetJobsByStatusAsync(JobStatus.Running);

        var materialized = result.ToList();
        Assert.True(materialized.Count == 1,
            $"GetJobsByStatusAsync(Running) must return the repository's single Running job unchanged; got {materialized.Count}.");
    }

    [Fact]
    public async Task GetRecurringJobsAsync_ShouldReturnRecurringJobs()
    {
        var jobs = new List<ScheduledJob>
        {
            CreateTestJob(1, "Recurring Job")
        };
        // Set RecurrenceType to make IsRecurring return true (IsRecurring is a computed property)
        jobs[0].RecurrenceType = RecurrenceType.Daily;

        _mockScheduleRepository.Setup(x => x.GetRecurringJobsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _query.GetRecurringJobsAsync();

        var materialized = result.ToList();
        Assert.True(materialized.Count == 1,
            $"GetRecurringJobsAsync must surface the repository's recurring job (RecurrenceType=Daily) unchanged; got {materialized.Count}. Manager must not re-evaluate IsRecurring.");
    }

    [Fact]
    public async Task GetOverdueJobsAsync_ShouldReturnOverdueJobs()
    {
        var jobs = new List<ScheduledJob> { CreateTestJob(1, "Overdue Job") };

        _mockScheduleRepository.Setup(x => x.GetOverdueJobsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobs);

        var result = await _query.GetOverdueJobsAsync();

        var materialized = result.ToList();
        Assert.True(materialized.Count == 1,
            $"GetOverdueJobsAsync must return the repository's overdue job unchanged; got {materialized.Count}. The 'overdue' definition is owned by the repository, not the manager.");
    }

    #endregion

    #region Helper Methods

    private static ScheduledJob CreateTestJob(int id, string name, JobStatus status = JobStatus.Scheduled)
    {
        return new ScheduledJob
        {
            Id = id,
            JobName = name,
            Status = status,
            StartTime = DateTime.UtcNow.AddHours(1),
            EndTime = DateTime.UtcNow.AddHours(2),
            RecurrenceType = RecurrenceType.None, // IsRecurring is computed from RecurrenceType
            IsSystemJob = false,
            CreatedAt = DateTime.UtcNow,
            ScraperConfiguration = new ScraperConfiguration { Id = 1, Name = "Test Scraper" }
        };
    }

    private static ScheduledJobExecution CreateTestExecution(int id, int jobId, JobStatus status)
    {
        return new ScheduledJobExecution
        {
            Id = id,
            ScheduledJobId = jobId,
            Status = status,
            StartedAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow
        };
    }

    #endregion
}
