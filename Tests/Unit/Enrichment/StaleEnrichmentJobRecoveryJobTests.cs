#nullable enable
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class StaleEnrichmentJobRecoveryJobTests
{
    private static (StaleEnrichmentJobRecoveryJob sut,
                    Mock<IBackgroundJobClient> hf,
                    Mock<IHubContext<ScraperHub>> hub,
                    Mock<IClientProxy> group,
                    SailboatNexusContext db)
        Build()
    {
        var hf = new Mock<IBackgroundJobClient>();
        var bc = new Mock<IEnrichmentBroadcaster>();
        var hub = new Mock<IHubContext<ScraperHub>>();
        var clients = new Mock<IHubClients>();
        var group = new Mock<IClientProxy>();
        clients.Setup(c => c.Group("Admins")).Returns(group.Object);
        hub.Setup(h => h.Clients).Returns(clients.Object);

        var db = EnrichmentTestFactory.NewInMemoryDb();
        var sut = new StaleEnrichmentJobRecoveryJob(db, hf.Object, bc.Object, hub.Object,
            Mock.Of<ILogger<StaleEnrichmentJobRecoveryJob>>());
        return (sut, hf, hub, group, db);
    }

    [Fact]
    public async Task ExecuteAsync_NoStaleJobs_NoBroadcast()
    {
        var (sut, hf, _, group, db) = Build();
        await sut.ExecuteAsync(CancellationToken.None);

        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        group.Verify(g => g.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_RetryableBelowMax_Requeues()
    {
        var (sut, hf, _, group, db) = Build();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.AwaitingCallback,
            StartedUtc = DateTime.UtcNow.AddHours(-2),
            IsRetryable = true,
            AttemptCount = 0,
            MaxAttempts = 3,
        });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        var job = db.BoatEnrichmentJobs.Single();
        Assert.Equal(EnrichmentStatus.Queued, job.Status);
        Assert.Null(job.CurrentStage);
        Assert.Null(job.CorrelationId);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once());
        group.Verify(g => g.SendCoreAsync(
            "StaleEnrichmentJobsRecovered",
            It.IsAny<object?[]>(),
            It.IsAny<CancellationToken>()), Times.Once());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_NonRetryable_DeadLetters()
    {
        var (sut, hf, _, _, db) = Build();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.Running,
            StartedUtc = DateTime.UtcNow.AddHours(-2),
            IsRetryable = false,
            AttemptCount = 1,
            MaxAttempts = 3,
        });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        var job = db.BoatEnrichmentJobs.Single();
        Assert.Equal(EnrichmentStatus.DeadLettered, job.Status);
        Assert.NotNull(job.CompletedUtc);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_RetryableAtMax_DeadLetters()
    {
        var (sut, hf, _, _, db) = Build();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.Running,
            StartedUtc = DateTime.UtcNow.AddHours(-2),
            IsRetryable = true,
            AttemptCount = 2,
            MaxAttempts = 3, // AttemptCount will be incremented to 3, not < 3
        });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        Assert.Equal(EnrichmentStatus.DeadLettered, db.BoatEnrichmentJobs.Single().Status);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_RecentJob_NotStale()
    {
        var (sut, hf, _, _, db) = Build();
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            Status = EnrichmentStatus.Running,
            StartedUtc = DateTime.UtcNow.AddMinutes(-5),
            IsRetryable = true,
            MaxAttempts = 3,
        });
        await db.SaveChangesAsync();

        await sut.ExecuteAsync(CancellationToken.None);

        Assert.Equal(EnrichmentStatus.Running, db.BoatEnrichmentJobs.Single().Status);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Never());
        db.Dispose();
    }
}
