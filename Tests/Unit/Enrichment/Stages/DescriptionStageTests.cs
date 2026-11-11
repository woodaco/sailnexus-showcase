#nullable enable
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment.Stages;

public class DescriptionStageTests
{
    private static EnrichmentContext Ctx(bool withSpecs = true)
    {
        return new EnrichmentContext
        {
            JobId = 1,
            Scope = EnrichmentScope.SingleBoat,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27", YearIntroduced = 1985 },
            ResolvedSpecs = withSpecs ? EnrichmentTestFactory.Catalina27Specs() : null,
        };
    }

    [Fact]
    public async Task Execute_NoResolvedSpecs_FailsNonRetryable()
    {
        var llm = new Mock<ILLMEngine>();
        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        var outcome = await sut.ExecuteAsync(Ctx(withSpecs: false), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
    }

    [Fact]
    public async Task Execute_LlmReturnsText_WritesToBoatAndContinues()
    {
        var llm = new Mock<ILLMEngine>();
        llm.Setup(l => l.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("  The Catalina 27 is a masthead sloop. It was produced from 1971.  ");

        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        var ctx = Ctx();
        var outcome = await sut.ExecuteAsync(ctx, CancellationToken.None);

        var cont = Assert.IsType<StageOutcome.Continue>(outcome);
        Assert.Equal("The Catalina 27 is a masthead sloop. It was produced from 1971.", cont.Next.GeneratedDescription);
        Assert.Equal("The Catalina 27 is a masthead sloop. It was produced from 1971.", ctx.WorkingBoat.HistoricalNotes);
    }

    [Fact]
    public async Task Execute_LlmReturnsEmpty_FailsRetryable()
    {
        var llm = new Mock<ILLMEngine>();
        llm.Setup(l => l.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("   ");

        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        var outcome = await sut.ExecuteAsync(Ctx(), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.True(fail.Retryable);
    }

    [Fact]
    public async Task Execute_LlmThrows_FailsRetryable()
    {
        var llm = new Mock<ILLMEngine>();
        llm.Setup(l => l.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("llm server down"));

        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        var outcome = await sut.ExecuteAsync(Ctx(), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.True(fail.Retryable);
    }

    [Fact]
    public async Task Execute_ExternalCancellation_Propagates()
    {
        var llm = new Mock<ILLMEngine>();
        llm.Setup(l => l.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .Returns<string, int, float, CancellationToken>((_, _, _, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                return Task.FromResult("ignored");
            });

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        // External cancellation surfaces as OperationCanceledException — the pipeline
        // catches it at the orchestrator level, not the stage level.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.ExecuteAsync(Ctx(), cts.Token));
    }

    [Fact]
    public async Task Execute_BuildsPromptWithMakeModelAndSpecs()
    {
        string? capturedPrompt = null;
        var llm = new Mock<ILLMEngine>();
        llm.Setup(l => l.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .Callback<string, int, float, CancellationToken>((p, _, _, _) => capturedPrompt = p)
            .ReturnsAsync("description");

        var sut = new DescriptionStage(llm.Object, Mock.Of<ILogger<DescriptionStage>>());
        await sut.ExecuteAsync(Ctx(), CancellationToken.None);

        Assert.NotNull(capturedPrompt);
        Assert.Contains("Catalina", capturedPrompt);
        Assert.Contains("27", capturedPrompt);
        Assert.Contains("Masthead Sloop", capturedPrompt);
        Assert.Contains("Frank Butler", capturedPrompt);
    }
}
