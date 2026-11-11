#nullable enable
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using System.Diagnostics.Metrics;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment;

public class BoatEnrichmentPipelineTests
{
    private sealed class StubStage : IEnrichmentStage
    {
        public EnrichmentStage Stage { get; }
        public Func<EnrichmentContext, CancellationToken, Task<StageOutcome>> Handler { get; }
        public int CallCount;

        public StubStage(EnrichmentStage stage, Func<EnrichmentContext, CancellationToken, Task<StageOutcome>> h)
        {
            Stage = stage;
            Handler = h;
        }

        public Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
        {
            Interlocked.Increment(ref CallCount);
            return Handler(ctx, ct);
        }
    }

    private sealed class TestMeterFactory : IMeterFactory
    {
        public Meter Create(MeterOptions options) => new(options);
        public void Dispose() { }
    }

    private static EnrichmentMetrics Metrics() => new(new TestMeterFactory(), new EnrichmentStageDurationCollector());

    private static StubStage PassThrough(EnrichmentStage s) =>
        new(s, (ctx, _) => Task.FromResult<StageOutcome>(new StageOutcome.Continue(ctx)));

    private static (BoatEnrichmentPipeline pipe, Mock<IEnrichmentJobStore> store, Mock<IEnrichmentBroadcaster> bc, SailboatNexusContext db)
        Build(IEnumerable<IEnrichmentStage> stages)
    {
        var store = new Mock<IEnrichmentJobStore>();
        var bc = new Mock<IEnrichmentBroadcaster>();
        var db = EnrichmentTestFactory.NewInMemoryDb();
        var pipe = new BoatEnrichmentPipeline(stages, store.Object, bc.Object, Metrics(), db, Mock.Of<SailNexus.Repositories.Concrete.IEnrichmentStageRunRepository>(), Mock.Of<ILogger<BoatEnrichmentPipeline>>());
        return (pipe, store, bc, db);
    }

    [Fact]
    public async Task Execute_JobNotFound_ReturnsFailed()
    {
        var (pipe, store, _, db) = Build(new[] { PassThrough(EnrichmentStage.SpecResolution) });
        store.Setup(s => s.LoadAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((BoatEnrichmentJob?)null);

        var result = await pipe.ExecuteAsync(99, CancellationToken.None);

        var fail = Assert.IsType<EnrichmentResult.Failed>(result);
        Assert.False(fail.Retryable);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_AlreadyCompleted_ShortCircuitsAsSuccess()
    {
        var job = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.Completed);
        job.BoatId = 42;
        var (pipe, store, _, db) = Build(new[] { PassThrough(EnrichmentStage.SpecResolution) });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var success = Assert.IsType<EnrichmentResult.Success>(result);
        Assert.Equal(42, success.BoatId);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_AlreadyCancelled_ShortCircuits()
    {
        var job = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.Cancelled);
        var (pipe, store, _, db) = Build(new[] { PassThrough(EnrichmentStage.SpecResolution) });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        Assert.IsType<EnrichmentResult.Cancelled>(result);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_AlreadyDeadLettered_ShortCircuits()
    {
        var job = EnrichmentTestFactory.Job(id: 1, status: EnrichmentStatus.DeadLettered);
        var (pipe, store, _, db) = Build(new[] { PassThrough(EnrichmentStage.SpecResolution) });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        Assert.IsType<EnrichmentResult.Cancelled>(result);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_HappyPath_RunsAllStagesAndCompletes()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        var stages = new[]
        {
            PassThrough(EnrichmentStage.SpecResolution),
            PassThrough(EnrichmentStage.PerformanceRatios),
            PassThrough(EnrichmentStage.Description),
            PassThrough(EnrichmentStage.Validation),
            PassThrough(EnrichmentStage.Persistence),
        };
        var (pipe, store, _, db) = Build(stages);
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        Assert.IsType<EnrichmentResult.Success>(result);
        Assert.Equal(EnrichmentStatus.Completed, job.Status);
        Assert.NotNull(job.CompletedUtc);
        foreach (var s in stages) Assert.Equal(1, s.CallCount);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_StageSuspend_ReturnsSuspendedAndSetsAwaitingCallback()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        var suspend = new StubStage(EnrichmentStage.SpecResolution,
            (_, _) => Task.FromResult<StageOutcome>(new StageOutcome.Suspend("waiting", "corr-1")));
        var (pipe, store, _, db) = Build(new[] { suspend, PassThrough(EnrichmentStage.PerformanceRatios) });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var s = Assert.IsType<EnrichmentResult.Suspended>(result);
        Assert.Equal("waiting", s.Reason);
        Assert.Equal(EnrichmentStatus.AwaitingCallback, job.Status);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_StageRequiresModeration_ReturnsRequiresModeration()
    {
        var job = EnrichmentTestFactory.Job(id: 1, scope: EnrichmentScope.Listing);
        var stage = new StubStage(EnrichmentStage.Persistence,
            (_, _) => Task.FromResult<StageOutcome>(new StageOutcome.RequiresModeration(new[] { 10, 20, 30 })));
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var mod = Assert.IsType<EnrichmentResult.RequiresModeration>(result);
        Assert.Equal(EnrichmentStatus.AwaitingModeration, job.Status);
        Assert.Equal(ModerationStatus.Pending, job.Moderation);
    }

    [Fact]
    public async Task Execute_RetryableFailBelowMax_SetsQueued()
    {
        var job = EnrichmentTestFactory.Job(id: 1, maxAttempts: 3);
        job.AttemptCount = 0;
        var stage = new StubStage(EnrichmentStage.SpecResolution,
            (_, _) => Task.FromResult<StageOutcome>(new StageOutcome.Fail("transient", Retryable: true)));
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var failed = Assert.IsType<EnrichmentResult.Failed>(result);
        Assert.True(failed.Retryable, "Retryable failure below max attempts must remain retryable so the job re-queues");
        Assert.Equal(EnrichmentStatus.Queued, job.Status);
        Assert.Equal(1, job.AttemptCount);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_NonRetryableFail_SetsFailed()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        var stage = new StubStage(EnrichmentStage.SpecResolution,
            (_, _) => Task.FromResult<StageOutcome>(new StageOutcome.Fail("bad input", Retryable: false)));
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var failed = Assert.IsType<EnrichmentResult.Failed>(result);
        Assert.False(failed.Retryable);
        Assert.Equal(EnrichmentStatus.Failed, job.Status);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_RetryableFailAtMaxAttempts_SetsDeadLettered()
    {
        var job = EnrichmentTestFactory.Job(id: 1, maxAttempts: 3);
        job.AttemptCount = 2;  // 2 + 1 = 3 = max
        var stage = new StubStage(EnrichmentStage.SpecResolution,
            (_, _) => Task.FromResult<StageOutcome>(new StageOutcome.Fail("still failing", Retryable: true)));
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        Assert.IsType<EnrichmentResult.DeadLettered>(result);
        Assert.Equal(EnrichmentStatus.DeadLettered, job.Status);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_StageThrows_BecomesRetryableFail()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        var stage = new StubStage(EnrichmentStage.SpecResolution,
            (_, _) => throw new InvalidOperationException("kaboom"));
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, CancellationToken.None);

        var failed = Assert.IsType<EnrichmentResult.Failed>(result);
        Assert.True(failed.Retryable, "Unhandled stage exceptions must be classified as retryable failures");
        Assert.Contains("unhandled", failed.Reason);
        db.Dispose();
    }

    [Fact]
    public async Task Execute_CancellationDuringStage_ReturnsCancelled()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        using var cts = new CancellationTokenSource();
        var stage = new StubStage(EnrichmentStage.SpecResolution, (_, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult<StageOutcome>(new StageOutcome.Continue(new EnrichmentContext
            {
                JobId = 1, Scope = EnrichmentScope.SingleBoat, WorkingBoat = new Boat { Make = "x", Model = "y" }
            }));
        });
        var (pipe, store, _, db) = Build(new[] { stage });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var result = await pipe.ExecuteAsync(1, cts.Token);

        Assert.IsType<EnrichmentResult.Cancelled>(result);
        Assert.Equal(EnrichmentStatus.Cancelled, job.Status);
        db.Dispose();
    }

    [Fact]
    public async Task Resume_WithMatches_SkipsSpecResolutionAndContinues()
    {
        var job = EnrichmentTestFactory.Job(id: 1);
        job.CurrentStage = EnrichmentStage.SpecResolution;

        var specCalled = false;
        var perfCalled = false;
        var spec = new StubStage(EnrichmentStage.SpecResolution, (_, _) =>
        {
            specCalled = true;
            return Task.FromResult<StageOutcome>(new StageOutcome.Fail("should not run", Retryable: false));
        });
        var perf = new StubStage(EnrichmentStage.PerformanceRatios, (ctx, _) =>
        {
            perfCalled = true;
            return Task.FromResult<StageOutcome>(new StageOutcome.Continue(ctx));
        });
        var persist = PassThrough(EnrichmentStage.Persistence);

        var (pipe, store, _, db) = Build(new IEnrichmentStage[] { spec, perf, persist });
        store.Setup(s => s.LoadAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var payload = new EnrichmentResultPayload(
            CorrelationId: "c1", JobId: 1, Outcome: EnrichmentOutcome.Success,
            Matches: new[] { EnrichmentTestFactory.Match(id: 7, confidence: 0.99) },
            FailureReason: null);

        var result = await pipe.ResumeAsync(1, payload, CancellationToken.None);

        Assert.IsType<EnrichmentResult.Success>(result);
        Assert.False(specCalled);
        Assert.True(perfCalled);
        db.Dispose();
    }
}
