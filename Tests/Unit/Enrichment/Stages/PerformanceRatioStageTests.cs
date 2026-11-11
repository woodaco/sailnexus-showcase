#nullable enable
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Enrichment.Stages;
using Xunit;

namespace SailNexus.Tests.Unit.Enrichment.Stages;

public class PerformanceRatioStageTests
{
    private static EnrichmentContext MakeContext(SailboatDataSpecs? specs)
    {
        return new EnrichmentContext
        {
            JobId = 1,
            Scope = EnrichmentScope.SingleBoat,
            WorkingBoat = new Boat { Make = "Catalina", Model = "27" },
            ResolvedSpecs = specs,
        };
    }

    [Fact]
    public async Task Execute_WithoutResolvedSpecs_ReturnsFail()
    {
        var sut = new PerformanceRatioStage();
        var outcome = await sut.ExecuteAsync(MakeContext(null), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.False(fail.Retryable);
    }

    [Fact]
    public async Task Execute_MissingSpecs_ReturnsFailWithFieldNames()
    {
        var sut = new PerformanceRatioStage();
        var partial = new SailboatDataSpecs(
            LengthOverallFt: null, LengthWaterlineFt: null, BeamFt: null, DraftFt: null,
            DisplacementLbs: null, BallastLbs: null, SailAreaSqFt: null,
            HullType: null, RigType: null, Designer: null, Builder: null,
            FirstYearBuilt: null, LastYearBuilt: null);

        var outcome = await sut.ExecuteAsync(MakeContext(partial), CancellationToken.None);

        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.Contains("missing", fail.Reason);
    }

    [Fact]
    public async Task Execute_ZeroValues_ReturnsFail()
    {
        var sut = new PerformanceRatioStage();
        var zero = EnrichmentTestFactory.Catalina27Specs() with { LengthWaterlineFt = 0m };
        var outcome = await sut.ExecuteAsync(MakeContext(zero), CancellationToken.None);
        var fail = Assert.IsType<StageOutcome.Fail>(outcome);
        Assert.Contains("positive", fail.Reason);
    }

    [Fact]
    public async Task Execute_Catalina27_ProducesContinue()
    {
        var sut = new PerformanceRatioStage();
        var outcome = await sut.ExecuteAsync(MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);
        Assert.IsType<StageOutcome.Continue>(outcome);
    }

    [Fact]
    public async Task Execute_Catalina27_ComputesDisplacementLengthRatio()
    {
        // D/L = (disp/2240) / (lwl/100)^3 = (6350/2240) / (21.83/100)^3
        //     = 2.8348 / 0.01040 ≈ 272.6
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        var boat = outcome.Next.WorkingBoat;
        Assert.NotNull(boat.DisplacementLengthRatio);
        Assert.InRange((double)boat.DisplacementLengthRatio!.Value, 270.0, 276.0);
    }

    [Fact]
    public async Task Execute_Catalina27_ComputesHullSpeed()
    {
        // Hull speed = 1.34 * sqrt(21.83) ≈ 6.26 kts
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        var boat = outcome.Next.WorkingBoat;
        Assert.NotNull(boat.HullSpeed);
        Assert.InRange((double)boat.HullSpeed!.Value, 6.20, 6.30);
    }

    [Fact]
    public async Task Execute_Catalina27_ComputesSailAreaDisplacementRatio()
    {
        // SA/D = SA / (disp_long * 35)^(2/3), disp_long = 6350/2240 = 2.8348
        // (2.8348 * 35)^(2/3) = 99.22^(2/3) ≈ 21.47
        // 340 / 21.47 ≈ 15.84
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        var boat = outcome.Next.WorkingBoat;
        Assert.NotNull(boat.SailAreaDisplacementRatio);
        Assert.InRange((double)boat.SailAreaDisplacementRatio!.Value, 15.0, 17.0);
    }

    [Fact]
    public async Task Execute_Catalina27_ComputesCapsizeScreeningFormula()
    {
        // CSF = beam / (disp/64)^(1/3) = 8.83 / (6350/64)^(1/3) = 8.83 / 99.22^(1/3)
        //     = 8.83 / 4.632 ≈ 1.91
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        var boat = outcome.Next.WorkingBoat;
        Assert.NotNull(boat.CapsizeScreeningFormula);
        Assert.InRange((double)boat.CapsizeScreeningFormula!.Value, 1.85, 1.95);
    }

    [Fact]
    public async Task Execute_Catalina27_ComputesComfortRatio()
    {
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        var boat = outcome.Next.WorkingBoat;
        Assert.NotNull(boat.ComfortRatio);
        Assert.True(boat.ComfortRatio > 0, $"ComfortRatio should be positive but was {boat.ComfortRatio}");
    }

    [Fact]
    public async Task Execute_CopiesSpecsOntoBoat()
    {
        var sut = new PerformanceRatioStage();
        var outcome = (StageOutcome.Continue)await sut.ExecuteAsync(
            MakeContext(EnrichmentTestFactory.Catalina27Specs()), CancellationToken.None);

        Assert.Equal(26.83m, outcome.Next.WorkingBoat.LengthOverall);
        Assert.Equal(8.83m, outcome.Next.WorkingBoat.Beam);
        Assert.Equal("Masthead Sloop", outcome.Next.WorkingBoat.RigType);
    }
}
