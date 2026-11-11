using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;
using SailNexus.Services.Search;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Search;

/// <summary>
/// Tests for <see cref="BoatSearchFilterService"/> — the boat-MODEL (specifications) search
/// path. Distinct from <c>Tests/Unit/Services/SearchFilterServiceTests</c>, which covers
/// <c>Services/Search/SearchFilterService</c> (the BoatListing path).
///
/// The class is a pure <see cref="IQueryable{T}"/> transform with no dependencies, so every
/// case below runs against an in-memory <c>List&lt;Boat&gt;.AsQueryable()</c>.
///
/// NOTE (documented finding, pinned not endorsed): the MaxYear clause is an OR —
/// <c>YearIntroduced &lt;= max || YearDiscontinued &lt;= max</c> — so a boat introduced in 2020
/// whose (nonsensical) YearDiscontinued is 1990 still matches MaxYear=2000. See
/// <see cref="ApplyAllFilters_MaxYear_MatchesEitherIntroducedOrDiscontinued_OrBranchQuirk"/>.
/// </summary>
[Trait("Category", "Unit")]
public class BoatSearchFilterServiceTests
{
    private readonly BoatSearchFilterService _sut = new();

    // ---------------------------------------------------------------------
    // Fixture helpers
    // ---------------------------------------------------------------------

    private static Boat MakeBoat(int id, string make = "Generic", string model = "Model")
        => new() { Id = id, Make = make, Model = model };

    private static IQueryable<Boat> Query(params Boat[] boats) => boats.AsQueryable();

    private static int[] Ids(IQueryable<Boat> query) => query.Select(b => b.Id).ToArray();

    private static int[] IdsUnordered(IQueryable<Boat> query)
        => query.Select(b => b.Id).OrderBy(i => i).ToArray();

    // ---------------------------------------------------------------------
    // Search — six columns, case-insensitive, whitespace no-op
    // ---------------------------------------------------------------------

    public static TheoryData<string, int> SearchColumnCases() => new()
    {
        { nameof(Boat.Make), 1 },
        { nameof(Boat.Model), 2 },
        { nameof(Boat.Designer), 3 },
        { nameof(Boat.DesignerFull), 4 },
        { nameof(Boat.Builder), 5 },
        { nameof(Boat.Notes), 6 },
    };

    private static Boat[] SixColumnSearchFixture() => new[]
    {
        new Boat { Id = 1, Make = "Sparkman & Stephens", Model = "Alpha" },
        new Boat { Id = 2, Make = "Aa", Model = "SPARKMAN Special" },
        new Boat { Id = 3, Make = "Bb", Model = "Bravo", Designer = "sparkman" },
        new Boat { Id = 4, Make = "Cc", Model = "Charlie", DesignerFull = "Olin Sparkman Jr." },
        new Boat { Id = 5, Make = "Dd", Model = "Delta", Builder = "SparkMan Yachts" },
        new Boat { Id = 6, Make = "Ee", Model = "Echo", Notes = "Refit by sparkman in 1998" },
        new Boat { Id = 7, Make = "Ff", Model = "Foxtrot" },
    };

    [Theory]
    [MemberData(nameof(SearchColumnCases))]
    public void ApplyAllFilters_Search_MatchesCaseInsensitivelyOnEachOfTheSixColumns(
        string columnUnderTest, int expectedId)
    {
        Assert.NotNull(columnUnderTest); // documents which column the row exercises

        var result = _sut.ApplyAllFilters(
            Query(SixColumnSearchFixture()),
            new BoatSearchRequest { Search = "sparkman" });

        Assert.Contains(expectedId, Ids(result));
    }

    [Fact]
    public void ApplyAllFilters_Search_ReturnsExactlyTheSixMatchingRowsAndNoOthers()
    {
        var result = _sut.ApplyAllFilters(
            Query(SixColumnSearchFixture()),
            new BoatSearchRequest { Search = "sparkman" });

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, IdsUnordered(result));
    }

    [Theory]
    [InlineData("SPARKMAN")]
    [InlineData("SpArKmAn")]
    [InlineData("sparkman")]
    public void ApplyAllFilters_Search_IsCaseInsensitiveOnTheSearchTermItself(string term)
    {
        var result = _sut.ApplyAllFilters(
            Query(SixColumnSearchFixture()),
            new BoatSearchRequest { Search = term });

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, IdsUnordered(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void ApplyAllFilters_Search_NullOrWhitespace_IsANoOp(string? term)
    {
        var result = _sut.ApplyAllFilters(
            Query(SixColumnSearchFixture()),
            new BoatSearchRequest { Search = term });

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_Search_NoMatch_ReturnsEmpty()
    {
        var result = _sut.ApplyAllFilters(
            Query(SixColumnSearchFixture()),
            new BoatSearchRequest { Search = "herreshoff" });

        Assert.Empty(Ids(result));
    }

    // ---------------------------------------------------------------------
    // Model — the only remaining singular text filter
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFilters_Model_MatchesSubstringCaseInsensitively()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "Catalina", Model = "Oceanis 41" },
            new Boat { Id = 2, Make = "Beneteau", Model = "OCEANIS 34" },
            new Boat { Id = 3, Make = "Hunter", Model = "First 40" },
            // Boat 4 carries the term in the MIDDLE of the model, and boat 5 at the very
            // end. Without them the filter could be StartsWith rather than Contains and
            // this test would not notice — the name promises substring matching, so the
            // fixture has to contain a non-prefix match to actually prove it.
            new Boat { Id = 4, Make = "Dufour", Model = "Grand OcEaNiS 50 Performance" },
            new Boat { Id = 5, Make = "Jeanneau", Model = "Sun Oceanis" },
        };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { Model = "oceanis" });

        Assert.Equal(new[] { 1, 2, 4, 5 }, IdsUnordered(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ApplyAllFilters_Model_NullOrWhitespace_IsANoOp(string? model)
    {
        var boats = new[] { MakeBoat(1), MakeBoat(2) };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { Model = model });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    // ---------------------------------------------------------------------
    // Multi-value contains filters
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFilters_Makes_IsAnOrAcrossValuesAndCaseInsensitiveContains()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "Catalina Yachts", Model = "34" },
            new Boat { Id = 2, Make = "Beneteau", Model = "40" },
            new Boat { Id = 3, Make = "Hunter", Model = "31" },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { Makes = new List<string> { "catalina", "BENETEAU" } });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_Makes_EmptyList_IsANoOp()
    {
        var boats = new[] { MakeBoat(1, "Catalina"), MakeBoat(2, "Hunter") };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { Makes = new List<string>() });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_Designers_MatchesEitherDesignerOrDesignerFull()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", Designer = "Bob Perry" },
            new Boat { Id = 2, Make = "B", Model = "b", DesignerFull = "Robert H. Perry" },
            new Boat { Id = 3, Make = "C", Model = "c", Designer = "Bill Tripp" },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { Designers = new List<string> { "perry" } });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_HullTypes_MatchesEitherHullTypeDetailedOrHullType()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", HullTypeDetailed = "Fin with rudder on skeg" },
            new Boat { Id = 2, Make = "B", Model = "b", HullType = "Monohull, fin keel" },
            new Boat { Id = 3, Make = "C", Model = "c", HullType = "Catamaran" },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { HullTypes = new List<string> { "fin" } });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_KeelTypes_MatchesEitherKeelTypeOrKeelOptions()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", KeelType = "Wing" },
            new Boat { Id = 2, Make = "B", Model = "b", KeelOptions = "Fin, Wing, Shoal" },
            new Boat { Id = 3, Make = "C", Model = "c", KeelType = "Full" },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { KeelTypes = new List<string> { "wing" } });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_RigTypes_MatchesEitherRiggingTypeDetailedOrRigType()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", RiggingTypeDetailed = "Fractional Sloop" },
            new Boat { Id = 2, Make = "B", Model = "b", RigType = "Sloop" },
            new Boat { Id = 3, Make = "C", Model = "c", RigType = "Ketch" },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { RigTypes = new List<string> { "sloop" } });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MultipleFiltersAreAnded()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "Catalina", Model = "34", LengthOverall = 34m },
            new Boat { Id = 2, Make = "Catalina", Model = "50", LengthOverall = 50m },
            new Boat { Id = 3, Make = "Hunter", Model = "34", LengthOverall = 34m },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest
            {
                Makes = new List<string> { "catalina" },
                MaxLength = 40m
            });

        Assert.Equal(new[] { 1 }, Ids(result));
    }

    [Fact]
    public void ApplyAllFilters_EmptyRequest_ReturnsEveryRowUnchanged()
    {
        var boats = new[] { MakeBoat(1), MakeBoat(2), MakeBoat(3) };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest());

        Assert.Equal(new[] { 1, 2, 3 }, Ids(result));
    }

    [Fact]
    public void ApplyAllFilters_IsIdempotent_ApplyingTheSameRequestTwiceChangesNothing()
    {
        var boats = SixColumnSearchFixture();
        var request = new BoatSearchRequest { Search = "sparkman" };

        var once = _sut.ApplyAllFilters(Query(boats), request);
        var twice = _sut.ApplyAllFilters(once, request);

        Assert.Equal(IdsUnordered(once), IdsUnordered(twice));
    }

    // ---------------------------------------------------------------------
    // Year — the special-cased Min/Max branches
    // ---------------------------------------------------------------------

    private static Boat[] YearFixture() => new[]
    {
        new Boat { Id = 1, Make = "A", Model = "a", YearIntroduced = 1995, YearDiscontinued = null },
        new Boat { Id = 2, Make = "B", Model = "b", YearIntroduced = 2020, YearDiscontinued = 1990 },
        new Boat { Id = 3, Make = "C", Model = "c", YearIntroduced = 2020, YearDiscontinued = 2021 },
        new Boat { Id = 4, Make = "D", Model = "d", YearIntroduced = null, YearDiscontinued = null },
    };

    [Fact]
    public void ApplyAllFilters_MaxYear_MatchesEitherIntroducedOrDiscontinued_OrBranchQuirk()
    {
        // NOTE: boat 2 (introduced 2020) passes MaxYear=2000 purely because its
        // YearDiscontinued is 1990. That is the documented OR-branch quirk, pinned here.
        var result = _sut.ApplyAllFilters(
            Query(YearFixture()),
            new BoatSearchRequest { MaxYear = 2000 });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinYear_RequiresANonNullYearIntroduced()
    {
        var result = _sut.ApplyAllFilters(
            Query(YearFixture()),
            new BoatSearchRequest { MinYear = 2000 });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinYear_BoundaryIsInclusive()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", YearIntroduced = 1999 },
            new Boat { Id = 2, Make = "B", Model = "b", YearIntroduced = 2000 },
            new Boat { Id = 3, Make = "C", Model = "c", YearIntroduced = 2001 },
        };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MinYear = 2000 });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MaxYear_BoundaryIsInclusive()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", YearIntroduced = 1999 },
            new Boat { Id = 2, Make = "B", Model = "b", YearIntroduced = 2000 },
            new Boat { Id = 3, Make = "C", Model = "c", YearIntroduced = 2001 },
        };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MaxYear = 2000 });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinAndMaxYearCombined_AreAnded()
    {
        var result = _sut.ApplyAllFilters(
            Query(YearFixture()),
            new BoatSearchRequest { MinYear = 2000, MaxYear = 2000 });

        // Only boat 2 satisfies both (intro >= 2000 AND discontinued 1990 <= 2000).
        Assert.Equal(new[] { 2 }, Ids(result));
    }

    // ---------------------------------------------------------------------
    // Capsize screening — the legacy MaxCapsizeRatio alias
    // ---------------------------------------------------------------------

    private static Boat[] CapsizeFixture() => new[]
    {
        new Boat { Id = 1, Make = "A", Model = "a", CapsizeScreeningFormula = 1.7m },
        new Boat { Id = 2, Make = "B", Model = "b", CapsizeScreeningFormula = 1.8m },
        new Boat { Id = 3, Make = "C", Model = "c", CapsizeScreeningFormula = 1.9m },
        new Boat { Id = 4, Make = "D", Model = "d", CapsizeScreeningFormula = null },
    };

    [Fact]
    public void ApplyAllFilters_MaxCapsizeRatio_ExcludesNullsAndIsInclusiveAtTheBound()
    {
        var result = _sut.ApplyAllFilters(
            Query(CapsizeFixture()),
            new BoatSearchRequest { MaxCapsizeRatio = 1.8m });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MaxCapsizeRatioLegacyAlias_BehavesIdenticallyToMaxCapsizeScreening()
    {
        var viaAlias = _sut.ApplyAllFilters(
            Query(CapsizeFixture()),
            new BoatSearchRequest { MaxCapsizeRatio = 1.8m });

        var viaCanonical = _sut.ApplyAllFilters(
            Query(CapsizeFixture()),
            new BoatSearchRequest { MaxCapsizeScreening = 1.8m });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(viaAlias));
        Assert.Equal(IdsUnordered(viaCanonical), IdsUnordered(viaAlias));
    }

    [Fact]
    public void ApplyAllFilters_MaxCapsizeScreening_AlsoExcludesRowsWithANullValue()
    {
        var result = _sut.ApplyAllFilters(
            Query(CapsizeFixture()),
            new BoatSearchRequest { MaxCapsizeScreening = 99m });

        Assert.Equal(new[] { 1, 2, 3 }, IdsUnordered(result));
    }

    // ---------------------------------------------------------------------
    // Blue-water heuristic constants
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFilters_BlueWaterCapable_PinsBothThresholdsInclusively()
    {
        var boats = new[]
        {
            // Exactly on both bounds — INCLUDED (>= 25 comfort, <= 2.0 capsize).
            new Boat { Id = 1, Make = "A", Model = "a", ComfortRatio = 25m, CapsizeScreeningFormula = 2.0m },
            // A hair under the comfort floor — EXCLUDED.
            new Boat { Id = 2, Make = "B", Model = "b", ComfortRatio = 24.99m, CapsizeScreeningFormula = 2.0m },
            // A hair over the capsize ceiling — EXCLUDED.
            new Boat { Id = 3, Make = "C", Model = "c", ComfortRatio = 25m, CapsizeScreeningFormula = 2.01m },
            // Null comfort — EXCLUDED.
            new Boat { Id = 4, Make = "D", Model = "d", ComfortRatio = null, CapsizeScreeningFormula = 1.5m },
            // Null capsize — EXCLUDED.
            new Boat { Id = 5, Make = "E", Model = "e", ComfortRatio = 40m, CapsizeScreeningFormula = null },
            // Comfortably inside both bounds — INCLUDED.
            new Boat { Id = 6, Make = "F", Model = "f", ComfortRatio = 33m, CapsizeScreeningFormula = 1.7m },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { BlueWaterCapable = true });

        Assert.Equal(new[] { 1, 6 }, IdsUnordered(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void ApplyAllFilters_BlueWaterCapable_NullOrFalse_IsANoOp(bool? flag)
    {
        // The guard is `== true`, so an explicit false does NOT invert the filter.
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", ComfortRatio = 25m, CapsizeScreeningFormula = 2.0m },
            new Boat { Id = 2, Make = "B", Model = "b", ComfortRatio = 10m, CapsizeScreeningFormula = 2.5m },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { BlueWaterCapable = flag });

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinBluewaterRating_IsAComfortRatioFloorThatExcludesNulls()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", ComfortRatio = 29.99m },
            new Boat { Id = 2, Make = "B", Model = "b", ComfortRatio = 30m },
            new Boat { Id = 3, Make = "C", Model = "c", ComfortRatio = 30.01m },
            new Boat { Id = 4, Make = "D", Model = "d", ComfortRatio = null },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { MinBluewaterRating = 30m });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    // ---------------------------------------------------------------------
    // Accommodation min-only ranges
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFilters_MinBerths_IsInclusiveMinOnly_AndHasNoUpperBound()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", Berths = 5 },
            new Boat { Id = 2, Make = "B", Model = "b", Berths = 6 },
            new Boat { Id = 3, Make = "C", Model = "c", Berths = 99 },
            new Boat { Id = 4, Make = "D", Model = "d", Berths = null },
        };

        var result = _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MinBerths = 6 });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinCabinsAndMinHeads_AreInclusiveMinOnlyAndExcludeNulls()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", Cabins = 2, Heads = 2 },
            new Boat { Id = 2, Make = "B", Model = "b", Cabins = 3, Heads = 1 },
            new Boat { Id = 3, Make = "C", Model = "c", Cabins = null, Heads = 3 },
        };

        Assert.Equal(new[] { 1, 2 }, IdsUnordered(
            _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MinCabins = 2 })));

        Assert.Equal(new[] { 1, 3 }, IdsUnordered(
            _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MinHeads = 2 })));

        Assert.Equal(new[] { 1 }, IdsUnordered(
            _sut.ApplyAllFilters(Query(boats), new BoatSearchRequest { MinCabins = 2, MinHeads = 2 })));
    }

    // ---------------------------------------------------------------------
    // Shared WhereInRange numeric filters
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFilters_LengthRange_BoundsAreInclusiveAndNullsAreExcluded()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", LengthOverall = 29.99m },
            new Boat { Id = 2, Make = "B", Model = "b", LengthOverall = 30m },
            new Boat { Id = 3, Make = "C", Model = "c", LengthOverall = 40m },
            new Boat { Id = 4, Make = "D", Model = "d", LengthOverall = 40.01m },
            new Boat { Id = 5, Make = "E", Model = "e", LengthOverall = null },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { MinLength = 30m, MaxLength = 40m });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_MinOnlyRange_LeavesTheUpperEndOpen()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", Displacement = 9_999m },
            new Boat { Id = 2, Make = "B", Model = "b", Displacement = 10_000m },
            new Boat { Id = 3, Make = "C", Model = "c", Displacement = 1_000_000m },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { MinDisplacement = 10_000m });

        Assert.Equal(new[] { 2, 3 }, IdsUnordered(result));
    }

    [Fact]
    public void ApplyAllFilters_EngineHorsepowerRange_UsesTheStandardHorsepowerColumn()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", EngineHorsepowerStandard = 20 },
            new Boat { Id = 2, Make = "B", Model = "b", EngineHorsepowerStandard = 30 },
            new Boat { Id = 3, Make = "C", Model = "c", EngineHorsepowerStandard = null },
        };

        var result = _sut.ApplyAllFilters(
            Query(boats),
            new BoatSearchRequest { MinEngineHP = 25, MaxEngineHP = 40 });

        Assert.Equal(new[] { 2 }, Ids(result));
    }

    // ---------------------------------------------------------------------
    // ApplySorting — 17 arms + aliases + default
    // ---------------------------------------------------------------------

    /// <summary>
    /// Three boats ordered so that EVERY sortable column ranks them 3 &lt; 2 &lt; 1.
    /// Ascending therefore yields [3, 2, 1] and descending [1, 2, 3] for every key.
    /// </summary>
    private static Boat[] SortFixture()
    {
        Boat Build(int id, string make, string model, int rank) => new()
        {
            Id = id,
            Make = make,
            Model = model,
            LengthOverall = rank * 10m,
            YearIntroduced = 1990 + rank,
            Displacement = rank * 1000m,
            ComfortRatio = rank * 5m,
            CapsizeScreeningFormula = rank * 0.5m,
            PHRFRating = rank * 20m,
            HullSpeed = rank * 1.5m,
            SailAreaTotal = rank * 100m,
            SailAreaDisplacementRatio = rank * 3m,
            Beam = rank * 2m,
            Draft = rank * 1.1m,
            UnitsBuilt = rank * 50,
            CreatedDate = new DateTime(2020, 1, rank, 0, 0, 0, DateTimeKind.Utc),
            Listings = Enumerable.Range(0, rank).Select(i => new BoatListing
            {
                Id = id * 100 + i,
                Title = $"L{i}",
                SourceUrl = $"https://example.test/{id}/{i}",
                Source = "Test",
                IsActive = true,
                Price = rank * 1000m
            }).ToList<BoatListing>()
        };

        return new[]
        {
            Build(1, "Charlie", "Zulu", 3),
            Build(2, "Bravo", "Yankee", 2),
            Build(3, "Alpha", "X-ray", 1),
        };
    }

    public static TheoryData<string> AllSortKeys() => new()
    {
        "make", "model", "length", "year", "displacement",
        "comfort", "comfortratio",
        "capsize", "capsizescreening",
        "phrf", "hullspeed", "sailarea", "sadisplacementratio",
        "beam", "draft", "unitsbuilt", "created", "listingcount",
        "averagelistingprice", "avgprice",
    };

    [Theory]
    [MemberData(nameof(AllSortKeys))]
    public void ApplySorting_EveryKey_AscendingYieldsTheExactExpectedOrder(string sortBy)
    {
        var result = _sut.ApplySorting(Query(SortFixture()), sortBy, "asc");

        Assert.Equal(new[] { 3, 2, 1 }, Ids(result));
    }

    [Theory]
    [MemberData(nameof(AllSortKeys))]
    public void ApplySorting_EveryKey_DescendingYieldsTheExactReverseOrder(string sortBy)
    {
        var result = _sut.ApplySorting(Query(SortFixture()), sortBy, "desc");

        Assert.Equal(new[] { 1, 2, 3 }, Ids(result));
    }

    [Theory]
    [MemberData(nameof(AllSortKeys))]
    public void ApplySorting_SortByIsCaseInsensitive(string sortBy)
    {
        var upper = _sut.ApplySorting(Query(SortFixture()), sortBy.ToUpperInvariant(), "asc");
        var mixed = _sut.ApplySorting(Query(SortFixture()), sortBy.ToUpperInvariant(), "DESC");

        Assert.Equal(new[] { 3, 2, 1 }, Ids(upper));
        Assert.Equal(new[] { 1, 2, 3 }, Ids(mixed));
    }

    [Theory]
    [InlineData("comfort", "comfortratio")]
    [InlineData("capsize", "capsizescreening")]
    [InlineData("averagelistingprice", "avgprice")]
    public void ApplySorting_AliasPairsProduceIdenticalOrder(string alias, string canonical)
    {
        var a = Ids(_sut.ApplySorting(Query(SortFixture()), alias, "asc"));
        var b = Ids(_sut.ApplySorting(Query(SortFixture()), canonical, "asc"));

        Assert.Equal(new[] { 3, 2, 1 }, a);
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("asc")]
    [InlineData("ASC")]
    [InlineData("ascending")]
    [InlineData("DESCENDING")]
    [InlineData("descend")]
    [InlineData("dsc")]
    [InlineData(" desc")]
    public void ApplySorting_OnlyTheExactStringDescRequestsDescending(string? sortDirection)
    {
        // The contract is `sortDirection?.ToLower() != "desc"` — anything else is ascending.
        var result = _sut.ApplySorting(Query(SortFixture()), "length", sortDirection);

        Assert.Equal(new[] { 3, 2, 1 }, Ids(result));
    }

    [Theory]
    [InlineData("desc")]
    [InlineData("DESC")]
    [InlineData("Desc")]
    [InlineData("dEsC")]
    public void ApplySorting_DescIsMatchedCaseInsensitively(string sortDirection)
    {
        var result = _sut.ApplySorting(Query(SortFixture()), "length", sortDirection);

        Assert.Equal(new[] { 1, 2, 3 }, Ids(result));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "desc")]
    [InlineData("", "asc")]
    [InlineData("nonsense", "desc")]
    [InlineData("price", "asc")]
    public void ApplySorting_DefaultArm_AlwaysOrdersByMakeThenModelAscending(
        string? sortBy, string? sortDirection)
    {
        // NOTE: the default arm ignores sortDirection entirely — "desc" does not reverse it.
        var boats = new[]
        {
            new Boat { Id = 1, Make = "Catalina", Model = "36" },
            new Boat { Id = 2, Make = "Beneteau", Model = "Oceanis 41" },
            new Boat { Id = 3, Make = "Catalina", Model = "30" },
        };

        var result = _sut.ApplySorting(Query(boats), sortBy, sortDirection);

        Assert.Equal(new[] { 2, 3, 1 }, Ids(result));
    }

    [Fact]
    public void ApplySorting_NullValuesSortFirstAscendingAndLastDescending()
    {
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", LengthOverall = 30m },
            new Boat { Id = 2, Make = "B", Model = "b", LengthOverall = null },
            new Boat { Id = 3, Make = "C", Model = "c", LengthOverall = 40m },
        };

        Assert.Equal(new[] { 2, 1, 3 }, Ids(_sut.ApplySorting(Query(boats), "length", "asc")));
        Assert.Equal(new[] { 3, 1, 2 }, Ids(_sut.ApplySorting(Query(boats), "length", "desc")));
    }

    [Fact]
    public void ApplySorting_ListingCount_CountsOnlyActiveListings()
    {
        Boat WithListings(int id, string make, int active, int inactive) => new()
        {
            Id = id,
            Make = make,
            Model = "m",
            Listings = Enumerable.Range(0, active + inactive).Select(i => new BoatListing
            {
                Id = id * 100 + i,
                Title = "t",
                SourceUrl = $"https://example.test/{id}/{i}",
                Source = "Test",
                IsActive = i < active,
                Price = 1000m
            }).ToList<BoatListing>()
        };

        var boats = new[]
        {
            WithListings(1, "A", active: 1, inactive: 9),
            WithListings(2, "B", active: 2, inactive: 0),
            WithListings(3, "C", active: 0, inactive: 5),
        };

        Assert.Equal(new[] { 3, 1, 2 }, Ids(_sut.ApplySorting(Query(boats), "listingcount", "asc")));
        Assert.Equal(new[] { 2, 1, 3 }, Ids(_sut.ApplySorting(Query(boats), "listingcount", "desc")));
    }

    [Fact]
    public void ApplySorting_AverageListingPrice_IgnoresInactiveListingsAndSortsNullAverageFirst()
    {
        Boat WithPrices(int id, params (decimal price, bool active)[] listings) => new()
        {
            Id = id,
            Make = "M",
            Model = "m",
            Listings = listings.Select((l, i) => new BoatListing
            {
                Id = id * 100 + i,
                Title = "t",
                SourceUrl = $"https://example.test/{id}/{i}",
                Source = "Test",
                IsActive = l.active,
                Price = l.price
            }).ToList<BoatListing>()
        };

        var boats = new[]
        {
            // Active average 200 (the 10_000 inactive listing must not count).
            WithPrices(1, (100m, true), (300m, true), (10_000m, false)),
            // Active average 50.
            WithPrices(2, (50m, true)),
            // No active listings at all -> null average.
            WithPrices(3, (999m, false)),
        };

        Assert.Equal(new[] { 3, 2, 1 }, Ids(_sut.ApplySorting(Query(boats), "averagelistingprice", "asc")));
        Assert.Equal(new[] { 1, 2, 3 }, Ids(_sut.ApplySorting(Query(boats), "averagelistingprice", "desc")));
    }

    [Fact]
    public void ApplySorting_IsDeterministic_RepeatedCallsProduceTheSameOrder()
    {
        var first = Ids(_sut.ApplySorting(Query(SortFixture()), "comfort", "asc"));
        var second = Ids(_sut.ApplySorting(Query(SortFixture()), "comfort", "asc"));

        Assert.Equal(new[] { 3, 2, 1 }, first);
        Assert.Equal(first, second);
    }

    // NOTE: a bare "ApplySorting over an EMPTY source returns empty and does not throw"
    // test used to sit here. It was removed during mutation verification: with no rows
    // the sort selectors never execute, so no semantic mutation of ApplySorting can make
    // it fail — it asserted a property guaranteed by LINQ itself, not by this code. The
    // theory below covers the real "nothing to aggregate" hazard instead: a boat whose
    // Listings collection is empty, which DOES execute the aggregate selectors.
    [Theory]
    [InlineData("listingcount")]
    [InlineData("averagelistingprice")]
    [InlineData("avgprice")]
    public void ApplySorting_BoatWithNoListings_SortsFirstAscendingOnTheAggregateKeys(string sortBy)
    {
        // A boat with an EMPTY Listings collection is the case that makes the
        // `(decimal?)` cast in the averagelistingprice arm load-bearing: averaging an
        // empty sequence of non-nullable decimal throws InvalidOperationException,
        // while the nullable projection yields null and sorts. The empty-source test
        // above cannot catch that, because with no rows the selector never runs.
        var boats = new[]
        {
            new Boat { Id = 1, Make = "A", Model = "a", Listings = new List<BoatListing>() },
            new Boat { Id = 2, Make = "B", Model = "b", LengthOverall = 30m,
                       Listings = new List<BoatListing>
                       {
                           new()
                           {
                               Id = 1,
                               Title = "t",
                               SourceUrl = "https://example.test/1",
                               Source = "Test",
                               IsActive = true,
                               Price = 1000m
                           }
                       } },
        };

        // Boat 1 has no listings at all: count 0, average null. Both sort FIRST
        // ascending and LAST descending. Asserting the exact order (rather than merely
        // "did not throw") is what makes this bite when an arm is dropped, when the
        // direction is mishandled, or when the aggregate reads the wrong collection.
        Assert.Equal(new[] { 1, 2 }, Ids(_sut.ApplySorting(Query(boats), sortBy, "asc")));
        Assert.Equal(new[] { 2, 1 }, Ids(_sut.ApplySorting(Query(boats), sortBy, "desc")));
    }

    // ---------------------------------------------------------------------
    // Filter + sort composed
    // ---------------------------------------------------------------------

    [Fact]
    public void ApplyAllFiltersThenApplySorting_ComposeIntoTheExpectedFilteredOrder()
    {
        var filtered = _sut.ApplyAllFilters(
            Query(SortFixture()),
            new BoatSearchRequest { MinLength = 20m });

        var sorted = _sut.ApplySorting(filtered, "length", "desc");

        Assert.Equal(new[] { 1, 2 }, Ids(sorted));
    }
}
