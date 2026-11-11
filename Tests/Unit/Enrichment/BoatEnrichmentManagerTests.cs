#nullable enable
using System.Linq.Expressions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class BoatEnrichmentManagerTests
{
    private static (BoatEnrichmentManager mgr,
                    Mock<IEnrichmentJobStore> store,
                    Mock<IEnrichmentBroadcaster> bc,
                    Mock<IBackgroundJobClient> hf,
                    SailboatNexusContext db)
        Build()
    {
        var store = new Mock<IEnrichmentJobStore>();
        var bc = new Mock<IEnrichmentBroadcaster>();
        var hf = new Mock<IBackgroundJobClient>();
        var db = EnrichmentTestFactory.NewInMemoryDb();
        var mgr = new BoatEnrichmentManager(db, store.Object, bc.Object, hf.Object,
            Mock.Of<ILogger<BoatEnrichmentManager>>());
        return (mgr, store, bc, hf, db);
    }

    private static StartEnrichmentRunRequest SingleBoatReq() =>
        new(Scope: EnrichmentScope.SingleBoat, Make: "Catalina", Model: "27", Year: 1985,
            BoatId: null, BoatListingId: null);

    [Fact]
    public async Task StartAsync_InvalidSingleBoatNoBoatIdOrMake_Throws()
    {
        var (mgr, _, _, _, db) = Build();
        var req = new StartEnrichmentRunRequest(EnrichmentScope.SingleBoat, null, null, null, null, null);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            mgr.StartAsync(req, userId: 1, CancellationToken.None));
        db.Dispose();
    }

    [Fact]
    public async Task StartAsync_ListingScopeWithoutListingId_Throws()
    {
        var (mgr, _, _, _, db) = Build();
        var req = new StartEnrichmentRunRequest(EnrichmentScope.Listing, null, null, null, null, null);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            mgr.StartAsync(req, 1, CancellationToken.None));
        db.Dispose();
    }

    [Fact]
    public async Task StartAsync_DuplicateWithoutForce_Throws()
    {
        var (mgr, store, _, _, db) = Build();
        var existing = EnrichmentTestFactory.Job(id: 5);
        store.Setup(s => s.FindDuplicateAsync(It.IsAny<StartEnrichmentRunRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            mgr.StartAsync(SingleBoatReq(), 1, CancellationToken.None));
        db.Dispose();
    }

    [Fact]
    public async Task StartAsync_ForceRefresh_CancelsExistingAndEnqueues()
    {
        var (mgr, store, _, hf, db) = Build();
        var existing = EnrichmentTestFactory.Job(id: 5, status: EnrichmentStatus.Running);
        store.Setup(s => s.FindDuplicateAsync(It.IsAny<StartEnrichmentRunRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        store.Setup(s => s.CreateAsync(It.IsAny<BoatEnrichmentJob>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BoatEnrichmentJob j, CancellationToken _) => { j.Id = 7; return j; });

        var req = SingleBoatReq() with { ForceRefresh = true };
        var dto = await mgr.StartAsync(req, userId: 99, CancellationToken.None);

        Assert.Equal(EnrichmentStatus.Cancelled, existing.Status);
        Assert.Equal(EnrichmentStatus.Queued, dto.Status);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.AtLeastOnce());
        db.Dispose();
    }

    [Fact]
    public async Task StartAsync_ModelScope_FansOutToBoats()
    {
        var (mgr, store, _, hf, db) = Build();
        store.Setup(s => s.CreateAsync(It.IsAny<BoatEnrichmentJob>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BoatEnrichmentJob j, CancellationToken _) => { j.Id = 1; return j; });

        db.Boats.Add(new Models.Listings.Boat { Id = 1, Make = "Catalina", Model = "27" });
        db.Boats.Add(new Models.Listings.Boat { Id = 2, Make = "Catalina", Model = "27" });
        db.Boats.Add(new Models.Listings.Boat { Id = 3, Make = "Catalina", Model = "30" });
        await db.SaveChangesAsync();

        var req = new StartEnrichmentRunRequest(EnrichmentScope.Model, "Catalina", "27", null, null, null);
        var dto = await mgr.StartAsync(req, 1, CancellationToken.None);

        Assert.Equal(EnrichmentScope.Model, dto.Scope);
        // Two children enqueued + parent not (parent just transitions to Running)
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Exactly(2));
        Assert.Equal(2, db.BoatEnrichmentJobs.Count());
        db.Dispose();
    }

    [Fact]
    public async Task ApproveAsync_FlipsModerationAndReenqueues()
    {
        var (mgr, store, _, hf, db) = Build();
        var job = EnrichmentTestFactory.Job(id: 1, scope: EnrichmentScope.Listing, status: EnrichmentStatus.AwaitingModeration);
        job.Matches.Add(new SailboatDataMatch { Id = 11, BoatName = "x" });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var dto = await mgr.ApproveAsync(1, matchId: 11, userId: 42, notes: "ok", CancellationToken.None);

        Assert.Equal(ModerationStatus.Approved, job.Moderation);
        Assert.Equal(EnrichmentStatus.Queued, job.Status);
        Assert.Equal(11, job.SelectedMatchId);
        Assert.Equal(11, dto.SelectedMatchId);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once());
        db.Dispose();
    }

    [Fact]
    public async Task ApproveAsync_WhenNotAwaitingModeration_Throws()
    {
        var (mgr, store, _, _, db) = Build();
        var job = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.Running);
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            mgr.ApproveAsync(1, 11, 1, null, CancellationToken.None));
        db.Dispose();
    }

    [Fact]
    public async Task RejectAsync_TerminatesJob()
    {
        var (mgr, store, _, _, db) = Build();
        var job = EnrichmentTestFactory.Job(id: 1, scope: EnrichmentScope.Listing, status: EnrichmentStatus.AwaitingModeration);
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        await mgr.RejectAsync(1, userId: 42, reason: "bad data", CancellationToken.None);

        Assert.Equal(ModerationStatus.Rejected, job.Moderation);
        Assert.Equal(EnrichmentStatus.Cancelled, job.Status);
        Assert.NotNull(job.CompletedUtc);
        Assert.Contains("bad data", job.FailureReason);
        db.Dispose();
    }

    [Fact]
    public async Task CancelAsync_TerminalState_Idempotent()
    {
        var (mgr, store, _, _, db) = Build();
        var job = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.Completed);
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        await mgr.CancelAsync(1, 42, CancellationToken.None);

        Assert.Equal(EnrichmentStatus.Completed, job.Status);
        store.Verify(s => s.SaveAsync(It.IsAny<BoatEnrichmentJob>(), It.IsAny<CancellationToken>()), Times.Never());
        db.Dispose();
    }

    [Fact]
    public async Task RetryAsync_OnlyFromTerminalFailure()
    {
        var (mgr, store, _, hf, db) = Build();
        var running = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.Running);
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(running);

        await Assert.ThrowsAsync<InvalidOperationException>(() => mgr.RetryAsync(1, 42, CancellationToken.None));

        var failed = EnrichmentTestFactory.Job(id: 2, status: EnrichmentStatus.Failed);
        failed.AttemptCount = 3;
        store.Setup(s => s.LoadAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(failed);

        await mgr.RetryAsync(2, 42, CancellationToken.None);

        Assert.Equal(EnrichmentStatus.Queued, failed.Status);
        Assert.Equal(0, failed.AttemptCount);
        hf.Verify(h => h.Create(It.IsAny<Job>(), It.IsAny<IState>()), Times.Once());
        db.Dispose();
    }

    [Fact]
    public async Task GetStatsAsync_ComputesAggregates()
    {
        var (mgr, _, _, _, db) = Build();
        var now = DateTime.UtcNow;
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat, Status = EnrichmentStatus.Completed,
            CreatedUtc = now.AddHours(-1), StartedUtc = now.AddMinutes(-30), CompletedUtc = now.AddMinutes(-20),
        });
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat, Status = EnrichmentStatus.Failed,
            CreatedUtc = now.AddHours(-1),
        });
        db.BoatEnrichmentJobs.Add(new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.Listing, Status = EnrichmentStatus.DeadLettered,
            CreatedUtc = now.AddHours(-1),
        });
        await db.SaveChangesAsync();

        var stats = await mgr.GetStatsAsync(now.AddDays(-1), now.AddMinutes(1), CancellationToken.None);

        Assert.Equal(3, stats.TotalJobs);
        Assert.Equal(1.0 / 3.0, stats.SuccessRate, 3);
        Assert.Equal(1, stats.DeadLetterCount);
        Assert.Equal(1, stats.ByStatus[EnrichmentStatus.Completed]);
        db.Dispose();
    }

    [Fact]
    public async Task ListAsync_PassesFilterAndMapsDtos()
    {
        var (mgr, store, _, _, db) = Build();
        var filter = new EnrichmentJobFilter(Page: 2, PageSize: 10);
        var job = EnrichmentTestFactory.Job(id: 7);
        store.Setup(s => s.QueryAsync(filter, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { job }, 55));

        var result = await mgr.ListAsync(filter, CancellationToken.None);

        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(55, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal(7, result.Items[0].Id);
        db.Dispose();
    }

    [Fact]
    public async Task GetAsync_ReturnsNull_WhenMissing()
    {
        var (mgr, store, _, _, db) = Build();
        store.Setup(s => s.LoadAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((BoatEnrichmentJob?)null);
        Assert.Null(await mgr.GetAsync(99, CancellationToken.None));
        db.Dispose();
    }
}
