using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Concrete.Boats.Models;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Regression guard for the boat-model -> BoatDto mapper (AUDIT_V3 finding #1 /
/// #14 "dropped spec fields"). MapToDtoAsync previously left 21 fields that exist on
/// both the Boat entity and BoatDto unmapped, so Specifications-modal rows, the
/// Hull/Rig/Engine filter dropdowns, and the boat-detail spec rows never rendered.
/// Commit d87b5b95 fixed 9 of them; this test pins the remaining 21 so a future
/// refactor that trims the object initializer cannot silently drop a column again.
/// </summary>
public sealed class BoatModelMappingHelpersTests : IDisposable
{
    private readonly SailboatNexusContext _context;

    public BoatModelMappingHelpersTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"boatmap-{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);
    }

    public void Dispose() => _context.Dispose();

    private static Boat BuildBoat() => new()
    {
        Id = 42,
        Make = "Catalina",
        Model = "355",
        // The 21 fields the regression test is guarding.
        SailAreaTotal = 512.75m,
        HullConfiguration = "Fin keel",
        KeelOptions = "Fin / Lift",
        InteriorLayout = "2-cabin, 2-head",
        EngineStandard = "Yanmar 4JH45",
        EngineHorsepowerStandard = 45,
        EngineFuelType = "Diesel",
        EngineOptions = "Nanni N27 diesel",
        MaxSpeed = 11.2m,
        CruisingSpeed = 8.5m,
        MotorRange = 220m,
        BoatType = "Cruiser",
        IntendedUse = "Coastal",
        CECategory = "B",
        BuildQuality = "Production",
        SailboatDataUrl = "https://www.sailboatdata.com/catalog.php?ID=123",
        WikipediaUrl = "https://en.wikipedia.org/wiki/Catalina_355",
        OfficialWebsite = "https://www.catalinayachts.com/355",
        SubmissionStatus = "Approved",
        IsUserSubmitted = true,
        ModerationNotes = "Verified against sailboatdata.com"
    };

    [Fact]
    public async Task MapToDto_CarriesEveryEntityBackedField()
    {
        var boat = BuildBoat();
        var dto = await BoatModelMappingHelpers.MapToDtoAsync(boat, _context);

        Assert.Equal("Catalina", dto.Make);
        Assert.Equal("355", dto.Model);

        // The 21 guarded fields — each must round-trip from the entity into the DTO.
        Assert.Equal(512.75m, dto.SailAreaTotal);
        Assert.Equal("Fin keel", dto.HullConfiguration);
        Assert.Equal("Fin / Lift", dto.KeelOptions);
        Assert.Equal("2-cabin, 2-head", dto.InteriorLayout);
        Assert.Equal("Yanmar 4JH45", dto.EngineStandard);
        Assert.Equal(45, dto.EngineHorsepowerStandard);
        Assert.Equal("Diesel", dto.EngineFuelType);
        Assert.Equal("Nanni N27 diesel", dto.EngineOptions);
        Assert.Equal(11.2m, dto.MaxSpeed);
        Assert.Equal(8.5m, dto.CruisingSpeed);
        Assert.Equal(220m, dto.MotorRange);
        Assert.Equal("Cruiser", dto.BoatType);
        Assert.Equal("Coastal", dto.IntendedUse);
        Assert.Equal("B", dto.CECategory);
        Assert.Equal("Production", dto.BuildQuality);
        Assert.Equal("https://www.sailboatdata.com/catalog.php?ID=123", dto.SailboatDataUrl);
        Assert.Equal("https://en.wikipedia.org/wiki/Catalina_355", dto.WikipediaUrl);
        Assert.Equal("https://www.catalinayachts.com/355", dto.OfficialWebsite);
        Assert.Equal("Approved", dto.SubmissionStatus);
        Assert.True(dto.IsUserSubmitted);
        Assert.Equal("Verified against sailboatdata.com", dto.ModerationNotes);
    }

    [Fact]
    public async Task MapToDto_DoesNotThrow_WithNoListingsOrImages()
    {
        // A bare boat with no active listings or images: the aggregate queries and
        // image projection must null/empty out cleanly rather than throw.
        var dto = await BoatModelMappingHelpers.MapToDtoAsync(BuildBoat(), _context);
        Assert.Equal(0, dto.ListingCount);
        Assert.Null(dto.AverageListingPrice);
        Assert.Null(dto.MedianListingPrice);
    }
}
