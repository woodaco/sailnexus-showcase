#nullable enable
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;
using Xunit;

namespace SailNexus.Tests.Integration.Enrichment;

/// <summary>
/// Integration-level coverage for the stale enrichment job recovery workflow.
/// Unlike the unit test, this exercises the job against an EF Core context
/// that goes through the full EF pipeline (change tracking, SaveChanges,
/// query translation) to prove the SQL-layer shape of the query and update
/// semantics. No Redis is required — this path is pure DB.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class EnrichmentRecoveryTests : IAsyncLifetime
{
    private SailboatNexusContext _db = null!;
    private Mock<IBackgroundJobClient> _hangfire = null!;
    private StaleEnrichmentJobRecoveryJob _sut = null!;

    public Task InitializeAsync()
    {
        var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"recovery_{Guid.NewGuid():N}")
            .Options;
        _db = new SailboatNexusContext(opts);
        _db.Database.EnsureCreated();

        _hangfire = new Mock<IBackgroundJobClient>();
        var broadcaster = new Mock<IEnrichmentBroadcaster>();
        var hub = new Mock<IHubContext<ScraperHub>>();
        var clients = new Mock<IHubClients>();
        var group = new Mock<IClientProxy>();
        clients.Setup(c => c.Group(It.IsAny<string>())).Returns(group.Object);
        hub.Setup(h => h.Clients).Returns(clients.Object);

        _sut = new StaleEnrichmentJobRecoveryJob(
            _db,
            _hangfire.Object,
            broadcaster.Object,
            hub.Object,
            NullLogger<StaleEnrichmentJobRecoveryJob>.Instance);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _db.Dispose();
        return Task.CompletedTask;
    }

    private async Task<BoatEnrichmentJob> SeedAsync(BoatEnrichmentJob job)
    {
        _db.BoatEnrichmentJobs.Add(job);
        await _db.SaveChangesAsync();
        return job;
    }

    [Fact]
    public async Task Execute_StaleRetryableBelowMax_RequeuesAndClearsContext()
    {
        var seeded = await SeedAsync(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.AwaitingCallback,
            StartedUtc = DateTime.UtcNow.AddHours(-1),
            IsRetryable = true,
            AttemptCount = 0,
            MaxAttempts = 3,
            CurrentStage = EnrichmentStage.SpecResolution,
            CorrelationId = "old-correlation-id",
        });

        await _sut.ExecuteAsync(CancellationToken.None);

        var reloaded = await _db.BoatEnrichmentJobs.SingleAsync(j => j.Id == seeded.Id);
        Assert.True(reloaded.Status == EnrichmentStatus.Queued,
            $"Stale retryable job (attempts {reloaded.AttemptCount}/{reloaded.MaxAttempts}) must be requeued, but status was {reloaded.Status}.");
        Assert.True(reloaded.AttemptCount == 1,
            $"AttemptCount must be incremented from 0 to 1 on requeue, but was {reloaded.AttemptCount}.");
        Assert.True(reloaded.CurrentStage is null,
            $"CurrentStage must be cleared on requeue so the worker re-runs from stage 1, but was {reloaded.CurrentStage}.");
        Assert.True(reloaded.CorrelationId is null,
            $"CorrelationId must be cleared on requeue so a fresh stream message id is used, but was '{reloaded.CorrelationId}'.");
        Assert.False(string.IsNullOrEmpty(reloaded.FailureReason),
            "FailureReason must record why the job was recovered (for operator visibility).");
        Assert.True(reloaded.CompletedUtc is null,
            $"Requeued jobs must NOT have CompletedUtc set — only terminal states (DeadLettered/Completed) stamp completion, but was {reloaded.CompletedUtc:o}.");
        _hangfire.Verify(
            h => h.Create(It.IsAny<Hangfire.Common.Job>(), It.IsAny<Hangfire.States.IState>()),
            Times.AtLeastOnce(),
            "Requeued jobs must be re-enqueued on Hangfire so a worker actually picks them up — recovery without enqueue is a silent stall.");
    }

    [Fact]
    public async Task Execute_StaleRetryableAtMax_DeadLetters()
    {
        var seeded = await SeedAsync(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.AwaitingCallback,
            StartedUtc = DateTime.UtcNow.AddHours(-1),
            IsRetryable = true,
            AttemptCount = 3,
            MaxAttempts = 3,
        });

        await _sut.ExecuteAsync(CancellationToken.None);

        var reloaded = await _db.BoatEnrichmentJobs.SingleAsync(j => j.Id == seeded.Id);
        Assert.True(reloaded.Status == EnrichmentStatus.DeadLettered,
            $"Job at MaxAttempts ({reloaded.AttemptCount}/{reloaded.MaxAttempts}) must transition to DeadLettered (no further retries), but was {reloaded.Status}.");
        Assert.True(reloaded.CompletedUtc is not null,
            "DeadLettered jobs must have CompletedUtc stamped so the dashboard can age them out.");
        _hangfire.Verify(
            h => h.Create(It.IsAny<Hangfire.Common.Job>(), It.IsAny<Hangfire.States.IState>()),
            Times.Never(),
            "Dead-lettered jobs must NOT be re-enqueued on Hangfire — that would create an infinite retry loop.");
    }

    [Fact]
    public async Task Execute_StaleNonRetryable_DeadLetters()
    {
        var seeded = await SeedAsync(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.AwaitingCallback,
            StartedUtc = DateTime.UtcNow.AddHours(-1),
            IsRetryable = false,
            AttemptCount = 0,
            MaxAttempts = 3,
        });

        await _sut.ExecuteAsync(CancellationToken.None);

        var reloaded = await _db.BoatEnrichmentJobs.SingleAsync(j => j.Id == seeded.Id);
        Assert.True(reloaded.Status == EnrichmentStatus.DeadLettered,
            $"Non-retryable stale jobs must dead-letter immediately regardless of AttemptCount, but status was {reloaded.Status}.");
        Assert.True(reloaded.CompletedUtc is not null,
            "Non-retryable dead-lettered jobs must have CompletedUtc stamped so the dashboard can age them out.");
        Assert.True(reloaded.AttemptCount == 0,
            $"Non-retryable jobs must NOT have their AttemptCount bumped on dead-letter (they never attempted again), but was {reloaded.AttemptCount}.");
        _hangfire.Verify(
            h => h.Create(It.IsAny<Hangfire.Common.Job>(), It.IsAny<Hangfire.States.IState>()),
            Times.Never(),
            "Non-retryable dead-lettered jobs must NOT be re-enqueued on Hangfire — IsRetryable=false is the contract that gates enqueue.");
    }

    [Fact]
    public async Task Execute_RecentJob_Untouched()
    {
        var seeded = await SeedAsync(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.AwaitingCallback,
            StartedUtc = DateTime.UtcNow.AddMinutes(-2),
            IsRetryable = true,
            AttemptCount = 0,
            MaxAttempts = 3,
            CurrentStage = EnrichmentStage.SpecResolution,
            CorrelationId = "still-fresh",
        });

        await _sut.ExecuteAsync(CancellationToken.None);

        var reloaded = await _db.BoatEnrichmentJobs.SingleAsync(j => j.Id == seeded.Id);
        Assert.True(reloaded.Status == EnrichmentStatus.AwaitingCallback,
            $"Recent jobs (StartedUtc 2 min ago) are inside the staleness window and must NOT be touched — status was {reloaded.Status}, expected AwaitingCallback.");
        Assert.True(reloaded.AttemptCount == 0,
            $"AttemptCount must remain 0 on a non-stale job (recovery is the only writer of this field), but was {reloaded.AttemptCount}.");
        Assert.True(reloaded.CurrentStage == EnrichmentStage.SpecResolution,
            $"CurrentStage must be preserved on a non-stale job, but was {reloaded.CurrentStage}.");
        Assert.True(reloaded.CorrelationId == "still-fresh",
            $"CorrelationId must be preserved on a non-stale job, but was '{reloaded.CorrelationId}'.");
        Assert.True(reloaded.CompletedUtc is null,
            $"Non-stale jobs must NOT have CompletedUtc set — only terminal states stamp completion, but was {reloaded.CompletedUtc:o}.");
        Assert.True(string.IsNullOrEmpty(reloaded.FailureReason),
            $"Non-stale jobs must NOT have FailureReason populated by recovery (recovery is the only writer of recovery-reasons), but was '{reloaded.FailureReason}'.");
        _hangfire.Verify(
            h => h.Create(It.IsAny<Hangfire.Common.Job>(), It.IsAny<Hangfire.States.IState>()),
            Times.Never(),
            "Non-stale jobs must NOT touch Hangfire — recovery is a no-op for jobs inside the staleness window.");
    }
}
