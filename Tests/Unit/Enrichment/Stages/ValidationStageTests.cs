#nullable enable
using Moq;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment.Stages;

public class ValidationStageTests
{
    private static IListingRepository ListingsStub() => new Mock<IListingRepository>().Object;
    private static EnrichmentContext Ctx(Boat b) => new()
    {
        JobId = 1,
        Scope = EnrichmentScope.SingleBoat,
        WorkingBoat = b,
    };

    [Fact]
    public async Task Execute_HappyBoat_ReturnsContinue()
    {
        var b = new Boat { Make = "Catalina", Model = "27", LengthOverall = 26m, Beam = 8m, Displacement = 6000m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Continue>(outcome);
    }

    [Fact]
    public async Task Execute_MissingMake_Fails()
    {
        var b = new Boat { Make = "", Model = "27" };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.Contains("make", fail.Reason);
    }

    [Fact]
    public async Task Execute_MissingModel_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "" };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.Contains("model", fail.Reason);
    }

    [Fact]
    public async Task Execute_NonPositiveLoa_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", LengthOverall = 0m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_NonPositiveBeam_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", Beam = -1m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_BeamLargerThanLoa_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", LengthOverall = 10m, Beam = 12m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.Contains("Beam", fail.Reason);
    }

    [Fact]
    public async Task Execute_NonPositiveDisplacement_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", Displacement = 0m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_ImplausibleDlRatio_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", DisplacementLengthRatio = 2000m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_ImplausibleSaDispRatio_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", SailAreaDisplacementRatio = 100m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_ImplausibleCapsize_Fails()
    {
        var b = new Boat { Make = "Catalina", Model = "27", CapsizeScreeningFormula = 10m };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Fail>(outcome);
    }

    [Fact]
    public async Task Execute_NullOptionalFields_Continues()
    {
        // Only Make and Model are required; others may be null.
        var b = new Boat { Make = "Catalina", Model = "27" };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        Assert.IsType<StageOutcome.Continue>(outcome);
    }

    [Fact]
    public async Task Execute_FailOutcomeIsNonRetryable()
    {
        var b = new Boat { Make = "", Model = "" };
        var sut = new ValidationStage(ListingsStub());
        var outcome = await sut.ExecuteAsync(Ctx(b), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
    }
}
