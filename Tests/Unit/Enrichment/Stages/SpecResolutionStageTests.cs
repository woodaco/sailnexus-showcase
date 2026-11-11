#nullable enable
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment.Stages;

public class SpecResolutionStageTests
{
    private static EnrichmentContext MakeContext(Boat? boat = null, IReadOnlyList<SailboatDataMatchDto>? matches = null)
    {
        var ctx = new EnrichmentContext
        {
            JobId = 42,
            Scope = EnrichmentScope.SingleBoat,
            WorkingBoat = boat ?? new Boat { Make = "Catalina", Model = "27" },
        };
        return matches is null ? ctx : ctx.With(matches);
    }

    [Fact]
    public async Task Execute_WithExistingMatches_ContinuesWithTopConfidence()
    {
        var store = new Mock<IEnrichmentJobStore>();
        var transport = new Mock<IEnrichmentTransport>();
        var lower = EnrichmentTestFactory.Match(id: 1, confidence: 0.6);
        var higher = EnrichmentTestFactory.Match(id: 2, confidence: 0.9);

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        var outcome = await sut.ExecuteAsync(MakeContext(matches: new[] { lower, higher }), CancellationToken.None);

        var cont = Assert.IsType<StageOutcome.Continue>(outcome);
        Assert.Equal(2, cont.Next.SelectedMatchId);
    }

    [Fact]
    public async Task Execute_NoJob_FailsNonRetryable()
    {
        var store = new Mock<IEnrichmentJobStore>();
        store.Setup(s => s.LoadAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync((BoatEnrichmentJob?)null);
        var transport = new Mock<IEnrichmentTransport>();

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        var outcome = await sut.ExecuteAsync(MakeContext(), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
    }

    [Fact]
    public async Task Execute_MissingMake_FailsNonRetryable()
    {
        var store = new Mock<IEnrichmentJobStore>();
        store.Setup(s => s.LoadAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(EnrichmentTestFactory.Job(id: 42));
        var transport = new Mock<IEnrichmentTransport>();

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        var outcome = await sut.ExecuteAsync(
            MakeContext(boat: new Boat { Make = "", Model = "27" }), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
        Assert.Contains("make", fail.Reason);
    }

    [Fact]
    public async Task Execute_PublishesRequestAndSuspends()
    {
        var job = EnrichmentTestFactory.Job(id: 42);
        var store = new Mock<IEnrichmentJobStore>();
        store.Setup(s => s.LoadAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        EnrichmentRequestPayload? captured = null;
        var transport = new Mock<IEnrichmentTransport>();
        transport.Setup(t => t.PublishRequestAsync(It.IsAny<EnrichmentRequestPayload>(), It.IsAny<CancellationToken>()))
            .Callback<EnrichmentRequestPayload, CancellationToken>((p, _) => captured = p)
            .Returns(Task.CompletedTask);

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        var outcome = await sut.ExecuteAsync(MakeContext(), CancellationToken.None);

        var suspend = Assert.IsType<StageOutcome.Suspend>(outcome);
        Assert.NotNull(captured);
        Assert.Equal(42, captured!.JobId);
        Assert.Equal("Catalina", captured.Make);
        Assert.Equal("27", captured.Model);
        Assert.Equal(suspend.CorrelationId, captured.CorrelationId);
        Assert.Equal(suspend.CorrelationId, job.CorrelationId);
    }

    [Fact]
    public async Task Execute_TransportThrows_FailsRetryable()
    {
        var job = EnrichmentTestFactory.Job(id: 42);
        var store = new Mock<IEnrichmentJobStore>();
        store.Setup(s => s.LoadAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        var transport = new Mock<IEnrichmentTransport>();
        transport.Setup(t => t.PublishRequestAsync(It.IsAny<EnrichmentRequestPayload>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        var outcome = await sut.ExecuteAsync(MakeContext(), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.True(fail.Retryable, "Transport publish failure (e.g. redis down) must be marked Retryable so the pipeline retries instead of dead-lettering");
        Assert.Contains("transport", fail.Reason);
    }

    [Fact]
    public async Task Execute_ListingScope_RequestsDomCapture()
    {
        var job = EnrichmentTestFactory.Job(id: 42, scope: EnrichmentScope.Listing);
        var store = new Mock<IEnrichmentJobStore>();
        store.Setup(s => s.LoadAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        EnrichmentRequestPayload? captured = null;
        var transport = new Mock<IEnrichmentTransport>();
        transport.Setup(t => t.PublishRequestAsync(It.IsAny<EnrichmentRequestPayload>(), It.IsAny<CancellationToken>()))
            .Callback<EnrichmentRequestPayload, CancellationToken>((p, _) => captured = p)
            .Returns(Task.CompletedTask);

        var ctx = new EnrichmentContext
        {
            JobId = 42,
            Scope = EnrichmentScope.Listing,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
        };

        var sut = new SpecResolutionStage(transport.Object, store.Object, Mock.Of<ILogger<SpecResolutionStage>>());
        await sut.ExecuteAsync(ctx, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.True(captured!.CaptureDom, "Listing-scope enrichment requests must set CaptureDom=true so Python can scrape the live listing page DOM");
    }
}
