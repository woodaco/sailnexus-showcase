using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Admin.SystemStatus;
using SailNexus.DTOs.Analytics.SystemMetrics;
using SailNexus.DTOs.Configuration;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Admin;
using SailNexus.Services.Llm.Managed;
using SailNexus.Services.SystemMetrics;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Admin;

/// <summary>
/// Verifies the sidebar service composes all six sources into a single
/// DTO with correct health derivation and per-source isolation. The
/// service resolves its DB-touching collaborators (DbContext, scraper
/// repo, configuration manager, enrichment manager) from a fresh scope
/// per parallel branch, so the test builds a real ServiceProvider and
/// hands the SUT its IServiceScopeFactory.
/// </summary>
public class SidebarSystemStatusServiceTests
{
    private readonly Mock<IScraperRunRepository> _runs = new(MockBehavior.Strict);
    private readonly Mock<ILlmRequestLogManager> _config = new(MockBehavior.Strict);
    private readonly Mock<IManagedLlmHealthProbe> _managed = new(MockBehavior.Strict);
    private readonly Mock<IBoatEnrichmentManager> _enrichment = new(MockBehavior.Strict);
    private readonly Mock<ISystemMetricsProvider> _metrics = new(MockBehavior.Strict);

    private readonly string _dbName = $"sidebar-status-{Guid.NewGuid()}";

    private (SidebarSystemStatusService Sut, ServiceProvider Provider) BuildSut()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SailboatNexusContext>(opts => opts.UseInMemoryDatabase(_dbName));
        services.AddScoped<IScraperRunRepository>(_ => _runs.Object);
        services.AddScoped<ILlmRequestLogManager>(_ => _config.Object);
        services.AddScoped<IBoatEnrichmentManager>(_ => _enrichment.Object);

        var provider = services.BuildServiceProvider();
        var sut = new SidebarSystemStatusService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            _managed.Object,
            _metrics.Object,
            provider.GetRequiredService<ILogger<SidebarSystemStatusService>>());
        return (sut, provider);
    }

    private async Task<SailboatNexusContext> NewDbAsync()
    {
        var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase(_dbName)
            .Options;
        var db = new SailboatNexusContext(opts);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private SystemMetricsSnapshot HealthySnapshot() => new()
    {
        CollectedAt = DateTime.UtcNow,
        Process = new ProcessMetrics
        {
            ProcessCpuPercent = 10,
            ProcessMemoryBytes = 700 * 1024 * 1024,
        },
        Containers = new ContainerMetrics
        {
            Available = true,
            Items = new List<ContainerMetric>
            {
                new() { Name = "backend", State = "running", Category = ContainerCategory.Application, CpuPercent = 5, MemoryBytes = 700_000_000 },
                new() { Name = "sqlserver", State = "running", Category = ContainerCategory.Infrastructure, CpuPercent = 3, MemoryBytes = 1_500_000_000 },
            },
        },
        Hangfire = new HangfireMetrics { Enqueued = 0, Failed = 0 },
        Redis = new RedisMetrics { UsedMemoryBytes = 0, ConnectedClients = 1, UptimeSeconds = 100 },
        Sql = new SqlMetrics { ConnectionCount = 5 },
    };

    private void SetupHealthyDefaults(int requests = 10, int failed = 0)
    {
        _runs.Setup(r => r.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<ScraperRun>());
        _config.Setup(c => c.GetLlmOverallStatsAsync(
                    It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
               .ReturnsAsync(new LlmOverallStatsDto
               {
                   TotalRequests = requests,
                   TotalFailed = failed,
                   OverallSuccessRate = requests == 0 ? 1.0 : (requests - failed) / (double)requests,
                   AvgDurationMs = 1200,
               });
        _managed.Setup(m => m.GetHealthSummaryAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ManagedLlmHealthSummary(3, 3, 3));
        _enrichment.Setup(e => e.GetStatsAsync(
                        It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new EnrichmentStatsDto(
                       From: DateTime.UtcNow.AddHours(-1),
                       To: DateTime.UtcNow,
                       TotalJobs: 5,
                       ByStatus: new Dictionary<EnrichmentStatus, int> { [EnrichmentStatus.Running] = 2 },
                       ByScope: new Dictionary<EnrichmentScope, int>(),
                       SuccessRate: 1.0,
                       AverageDurationSeconds: 12,
                       DeadLetterCount: 0));
        _metrics.Setup(p => p.GetSnapshotAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(HealthySnapshot());
    }

    [Fact]
    public async Task AllSourcesHealthy_ProducesHealthyLevel()
    {
        SetupHealthyDefaults();
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Healthy, result.Health);
        Assert.Null(result.HealthReason);
        Assert.NotNull(result.Scrapers);
        Assert.NotNull(result.Llm);
        Assert.NotNull(result.ManagedLlm);
        Assert.NotNull(result.Enrichment);
        Assert.NotNull(result.Resources);
    }

    [Fact]
    public async Task ContainerExited_ProducesCriticalLevelWithContainerName()
    {
        SetupHealthyDefaults();
        var snapshot = HealthySnapshot();
        snapshot.Containers!.Items.Add(new ContainerMetric
        {
            Name = "sailnexus-llama-3-qwen",
            State = "exited",
            Category = ContainerCategory.ManagedLlm,
        });
        _metrics.Reset();
        _metrics.Setup(p => p.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Critical, result.Health);
        Assert.Contains("sailnexus-llama-3-qwen", result.HealthReason);
        Assert.Equal(1, result.Resources?.UnhealthyContainerCount);
    }

    [Fact]
    public async Task LlmErrorRate30Percent_ProducesCriticalLevel()
    {
        SetupHealthyDefaults(requests: 10, failed: 3);
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Critical, result.Health);
        Assert.Contains("LLM error rate", result.HealthReason);
    }

    [Fact]
    public async Task LlmErrorRate10Percent_ProducesDegradedLevel()
    {
        SetupHealthyDefaults(requests: 20, failed: 2);
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Degraded, result.Health);
        Assert.Contains("LLM error rate", result.HealthReason);
    }

    [Fact]
    public async Task BackendCpu85_DegradesWhenEverythingElseGreen()
    {
        SetupHealthyDefaults();
        var snapshot = HealthySnapshot();
        snapshot.Process!.ProcessCpuPercent = 85;
        _metrics.Reset();
        _metrics.Setup(p => p.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Degraded, result.Health);
        Assert.Contains("backend CPU", result.HealthReason);
    }

    [Fact]
    public async Task EnrichmentDeadLetter_ProducesCriticalLevel()
    {
        SetupHealthyDefaults();
        _enrichment.Reset();
        _enrichment.Setup(e => e.GetStatsAsync(
                        It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new EnrichmentStatsDto(
                       From: DateTime.UtcNow.AddHours(-1),
                       To: DateTime.UtcNow,
                       TotalJobs: 3,
                       ByStatus: new Dictionary<EnrichmentStatus, int>(),
                       ByScope: new Dictionary<EnrichmentScope, int>(),
                       SuccessRate: 0.5,
                       AverageDurationSeconds: 30,
                       DeadLetterCount: 2));
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Critical, result.Health);
        Assert.Contains("DLQ", result.HealthReason);
    }

    [Fact]
    public async Task ManagedLlmHealthProbeThrows_NullsThatSectionButOthersPopulated()
    {
        SetupHealthyDefaults();
        _managed.Reset();
        _managed.Setup(m => m.GetHealthSummaryAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("docker socket gone"));
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Null(result.ManagedLlm);
        Assert.NotNull(result.Llm);
        Assert.NotNull(result.Scrapers);
        // Single source failing should NOT downgrade pill on its own.
        Assert.Equal(SystemHealthLevel.Healthy, result.Health);
    }

    [Fact]
    public async Task HangfireFailedAboveThreshold_ProducesCriticalLevel()
    {
        SetupHealthyDefaults();
        var snapshot = HealthySnapshot();
        snapshot.Hangfire!.Failed = 25;
        _metrics.Reset();
        _metrics.Setup(p => p.GetSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(SystemHealthLevel.Critical, result.Health);
        Assert.Contains("Hangfire", result.HealthReason);
    }

    [Fact]
    public async Task ScraperRunsAggregated_RunningCountAndFailureWindow()
    {
        SetupHealthyDefaults();
        _runs.Reset();
        _runs.Setup(r => r.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<ScraperRun>
             {
                 new() { Id = 1, Status = ScraperRunStatus.Running },
                 new() { Id = 2, Status = ScraperRunStatus.Running },
             });

        // Seed the shared in-memory database (the SUT's scoped DbContext
        // resolves to the same backing store via the shared dbName).
        await using (var seed = await NewDbAsync())
        {
            seed.ScraperConfigurations.Add(new ScraperConfiguration { Id = 1, Name = "a", IsActive = true });
            seed.ScraperConfigurations.Add(new ScraperConfiguration { Id = 2, Name = "b", IsActive = true });
            seed.ScraperConfigurations.Add(new ScraperConfiguration { Id = 3, Name = "c", IsActive = false });
            seed.ScraperRuns.Add(new ScraperRun
            {
                Id = 99,
                ScraperConfigurationId = 1,
                StartTime = DateTime.UtcNow.AddMinutes(-30),
                EndTime = DateTime.UtcNow.AddMinutes(-1),
                Status = ScraperRunStatus.Failed,
            });
            await seed.SaveChangesAsync();
        }

        var (sut, provider) = BuildSut();
        await using var _ = provider;

        var result = await sut.GetAsync();

        Assert.Equal(2, result.Scrapers?.RunningNow);
        Assert.Equal(2, result.Scrapers?.EnabledTotal);
        Assert.Equal(1, result.Scrapers?.ErrorsLastHour);
    }
}
