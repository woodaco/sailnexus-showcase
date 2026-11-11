using SailNexus.DTOs.Boats;
using Xunit;

namespace SailNexus.Tests.Unit.DTOs;

/// <summary>
/// Tests for BoatListingDto.SpecCompleteness — the fraction (0–1, 2 dp) of core
/// searchable specs populated. Mirrors the tracked set in
/// SpecCoverageAnalysisJob.
/// </summary>
public class BoatListingDtoSpecCompletenessTests
{
    private BoatListingDto Build(
        decimal? lengthOverall = null, decimal? beam = null, decimal? draft = null,
        decimal? displacement = null, int? year = null,
        string? hullMaterial = null,
        string? keelType = null,
        string? engineType = null,
        int? engineHorsepower = null, int? cabins = null,
        BoatDto? boat = null)
    {
        return new BoatListingDto
        {
            Source = "test",
            SourceUrl = "http://test.com",
            LengthOverall = lengthOverall,
            Beam = beam,
            Draft = draft,
            Displacement = displacement,
            Year = year,
            HullMaterial = hullMaterial,
            KeelType = keelType,
            EngineType = engineType,
            EngineHorsepower = engineHorsepower,
            Cabins = cabins,
            Boat = boat,
        };
    }

    [Fact]
    public void SpecCompleteness_AllNull_ShouldReturnZero()
    {
        var dto = Build();
        Assert.Equal(0m, dto.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_AllPopulated_ShouldReturnOne()
    {
        var dto = Build(
            lengthOverall: 40, beam: 14, draft: 5, displacement: 30000,
            year: 2020, hullMaterial: "Fiberglass", keelType: "Keel",
            engineType: "Diesel", engineHorsepower: 50, cabins: 2,
            boat: new BoatDto { RiggingTypeDetailed = "Sloop" });
        Assert.Equal(1m, dto.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_PartiallyPopulated_ShouldReflectFraction()
    {
        // 6 of 10 fields populated: length, beam, draft, year, hull material, keel type
        var dto = Build(
            lengthOverall: 40, beam: 14, draft: 5,
            year: 2020, hullMaterial: "Fiberglass", keelType: "Keel");
        Assert.Equal(0.6m, dto.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_EngineTypeOrHP_EitherCounts()
    {
        var dtoA = Build(engineType: "Diesel");
        var dtoB = Build(engineHorsepower: 50);

        Assert.Equal(0.1m, dtoA.SpecCompleteness);
        Assert.Equal(0.1m, dtoB.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_KeelTypeFallback_ShouldCount()
    {
        // Track(!string.IsNullOrWhiteSpace(KeelType) || !string.IsNullOrWhiteSpace(Keel))
        // Keel = Boat?.KeelType
        var dtoA = Build(keelType: "Keel");
        var dtoB = Build(boat: new BoatDto { KeelType = "Fin" });

        Assert.Equal(0.1m, dtoA.SpecCompleteness);
        Assert.Equal(0.1m, dtoB.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_RigFallback_ShouldCount()
    {
        // Rig = Boat?.RiggingTypeDetailed ?? EffectiveRigType
        var dto = Build(boat: new BoatDto { RiggingTypeDetailed = "Cutter" });
        Assert.Equal(0.1m, dto.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_HullFallback_ShouldCount()
    {
        // Track(!string.IsNullOrWhiteSpace(HullMaterial) || !string.IsNullOrWhiteSpace(EffectiveHullType))
        // EffectiveHullType = Boat?.HullTypeDetailed
        var dto = Build(boat: new BoatDto { HullTypeDetailed = "Monohull" });
        Assert.Equal(0.1m, dto.SpecCompleteness);
    }

    [Fact]
    public void SpecCompleteness_RoundedToTwoDecimals()
    {
        var dto = Build(year: 2020);
        Assert.Equal(0.1m, dto.SpecCompleteness);
    }
}
