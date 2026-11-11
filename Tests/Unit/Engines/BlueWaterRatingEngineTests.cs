using FluentAssertions;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

public class BlueWaterRatingEngineTests
{
    private readonly BlueWaterRatingEngine _sut = new();

    private static BoatListing MinimalListing(int id = 1) => new()
    {
        Id = id,
        Title = "Test Listing",
        SourceUrl = "https://example.com/listing/" + id,
        Source = "test",
        Description = "",
        Equipment = new List<string>(),
        Electronics = new List<string>(),
        Safety = new List<string>(),
    };

    [Fact]
    public void ComputeRating_NullListing_Throws()
    {
        Action act = () => _sut.ComputeRating(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ComputeRating_EmptyListing_PopulatesIdentityAndAttribution()
    {
        var listing = MinimalListing(id: 42);

        var rating = _sut.ComputeRating(listing);

        rating.BoatListingId.Should().Be(42);
        rating.RatedBy.Should().Be("System");
        rating.RatingDate.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ComputeRating_AllScoresClampedToTen()
    {
        // A listing engineered to max every category — none should exceed 10.
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Maxed Bluewater Cutter",
            SourceUrl = "https://example.com/listing/max",
            Source = "test",
            Description = "watermaker, ssb, solar panels, wind vane, liferaft, epirb, radar, "
                + "vhf, ais transponder, storm jib, pilot house, reefing, staysail, furling jib, "
                + "spare parts, solid fiberglass, skeg rudder, reinforced bow",
            Equipment = new List<string> { "autopilot, chartplotter, gps" },
            Electronics = new List<string>(),
            Safety = new List<string>(),
            HullMaterial = "Steel",
            KeelType = "Full Keel",
            RigType = "Cutter",
            EngineType = "Diesel",
            LengthOverall = 50m,
            WaterCapacity = 200m,
            FuelCapacity = 150m,
            Year = DateTime.UtcNow.Year - 2,
            Cabins = 4,
            Berths = 8,
            Heads = 2,
            Condition = "Excellent",
        };

        var rating = _sut.ComputeRating(listing);

        rating.SeaworthinessScore.Should().BeLessOrEqualTo(10);
        rating.SelfSufficiencyScore.Should().BeLessOrEqualTo(10);
        rating.HandlingScore.Should().BeLessOrEqualTo(10);
        rating.SafetyScore.Should().BeLessOrEqualTo(10);
        rating.ComfortScore.Should().BeLessOrEqualTo(10);
        rating.ReliabilityScore.Should().BeLessOrEqualTo(10);
        rating.OverallScore.Should().BeGreaterThan(7m, "fully-equipped bluewater boat must score well overall");
        rating.OverallScore.Should().BeLessOrEqualTo(10m);
    }

    [Fact]
    public void ComputeRating_DetectsFeatureFlagsFromDescription()
    {
        var listing = MinimalListing();
        listing.Description = "EPIRB, radar, watermaker, GPS chartplotter, autopilot, VHF, "
            + "AIS transponder, storm jib, dodger, in-mast furling, staysail, roller furling, "
            + "ham radio, solar panel, wind vane, liferaft, spare parts kit, solid glass, skeg-hung rudder";

        var rating = _sut.ComputeRating(listing);

        rating.HasEPIRB.Should().BeTrue();
        rating.HasRadar.Should().BeTrue();
        rating.HasWatermaker.Should().BeTrue();
        rating.HasGPS.Should().BeTrue();
        rating.HasChartplotter.Should().BeTrue();
        rating.HasAutopilot.Should().BeTrue();
        rating.HasVHFRadio.Should().BeTrue();
        rating.HasAIS.Should().BeTrue();
        rating.HasStormSails.Should().BeTrue();
        rating.HasProtectedCockpit.Should().BeTrue();
        rating.HasReefableMainsail.Should().BeTrue();
        rating.HasStaysail.Should().BeTrue();
        rating.HasFurlingJib.Should().BeTrue();
        rating.HasSSBRadio.Should().BeTrue();
        rating.HasSolarPanels.Should().BeTrue();
        rating.HasWindVane.Should().BeTrue();
        rating.HasLiferaft.Should().BeTrue();
        rating.HasSparePartsKit.Should().BeTrue();
        rating.HasSolidGlassHull.Should().BeTrue();
        rating.HasSkegRudder.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_FeatureFlags_RemainFalseOnEmptyText()
    {
        var listing = MinimalListing();

        var rating = _sut.ComputeRating(listing);

        rating.HasWatermaker.Should().BeFalse();
        rating.HasEPIRB.Should().BeFalse();
        rating.HasRadar.Should().BeFalse();
        rating.HasLiferaft.Should().BeFalse();
        rating.HasSolarPanels.Should().BeFalse();
        rating.HasAIS.Should().BeFalse();
    }

    [Fact]
    public void ComputeRating_DieselEngine_MarksReliableDieselFlag()
    {
        var listing = MinimalListing();
        listing.EngineType = "Yanmar Diesel 4JH";

        var rating = _sut.ComputeRating(listing);

        rating.HasReliableDieselEngine.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_GasEngine_DoesNotMarkReliableDieselFlag()
    {
        var listing = MinimalListing();
        listing.EngineType = "Atomic 4 Gas";

        var rating = _sut.ComputeRating(listing);

        rating.HasReliableDieselEngine.Should().BeFalse();
    }

    [Fact]
    public void ComputeRating_WaterCapacity_FlagRespectsLengthScaledMinimum()
    {
        // 40-foot boat needs max(50, 40 * 2) = 80 gallons
        var listing = MinimalListing();
        listing.LengthOverall = 40m;
        listing.WaterCapacity = 79m;

        var rating = _sut.ComputeRating(listing);

        rating.MeetsMinimumWaterCapacity.Should().BeFalse();
    }

    [Fact]
    public void ComputeRating_WaterCapacity_FlagSetWhenAtThreshold()
    {
        var listing = MinimalListing();
        listing.LengthOverall = 40m;
        listing.WaterCapacity = 80m;

        var rating = _sut.ComputeRating(listing);

        rating.MeetsMinimumWaterCapacity.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_FuelCapacity_FlagRespectsLengthScaledMinimum()
    {
        // 40-foot boat needs max(40, 40 * 1.5) = 60 gallons
        var listing = MinimalListing();
        listing.LengthOverall = 40m;
        listing.FuelCapacity = 59m;

        var rating = _sut.ComputeRating(listing);

        rating.MeetsMinimumFuelCapacity.Should().BeFalse();
    }

    [Fact]
    public void ComputeRating_FuelCapacity_AtThresholdSatisfies()
    {
        var listing = MinimalListing();
        listing.LengthOverall = 40m;
        listing.FuelCapacity = 60m;

        var rating = _sut.ComputeRating(listing);

        rating.MeetsMinimumFuelCapacity.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_AdequateStorage_FlagSetAt35Feet()
    {
        var listing = MinimalListing();
        listing.LengthOverall = 35m;

        var rating = _sut.ComputeRating(listing);

        rating.HasAdequateStorage.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_AdequateStorage_FlagFalseUnder35Feet()
    {
        var listing = MinimalListing();
        listing.LengthOverall = 34m;

        var rating = _sut.ComputeRating(listing);

        rating.HasAdequateStorage.Should().BeFalse();
    }

    [Fact]
    public void ComputeRating_OverallScore_IsWeightedAverageOfCategoryScores()
    {
        // Build a listing with predictable category scores, then verify the
        // documented weighting: sea(.25) + selfSuff(.15) + handling(.15) +
        // safety(.20) + comfort(.10) + reliability(.15).
        var listing = MinimalListing();
        listing.HullMaterial = "Fiberglass";
        listing.KeelType = "Full Keel";
        listing.LengthOverall = 40m;
        listing.RigType = "Cutter";
        listing.EngineType = "Diesel";
        listing.Year = DateTime.UtcNow.Year - 5;
        listing.Condition = "Excellent";

        var rating = _sut.ComputeRating(listing);

        var expected = decimal.Round(
            rating.SeaworthinessScore * 0.25m +
            rating.SelfSufficiencyScore * 0.15m +
            rating.HandlingScore * 0.15m +
            rating.SafetyScore * 0.20m +
            rating.ComfortScore * 0.10m +
            rating.ReliabilityScore * 0.15m,
            1);

        rating.OverallScore.Should().Be(expected);
    }

    [Fact]
    public void ComputeRating_BoatModelFallback_UsedWhenListingFieldNull()
    {
        // listing.LengthOverall null but listing.Boat.LengthOverall present → engine should
        // use the model fallback for capacity/length-based scoring.
        var listing = MinimalListing();
        listing.LengthOverall = null;
        listing.WaterCapacity = null;
        listing.Boat = new Boat
        {
            Make = "TestMake",
            Model = "TestModel",
            LengthOverall = 50m,
            WaterCapacity = 120m,
        };

        var rating = _sut.ComputeRating(listing);

        // 50ft boat needs max(50, 50*2) = 100; 120 satisfies.
        rating.MeetsMinimumWaterCapacity.Should().BeTrue();
        rating.HasAdequateStorage.Should().BeTrue();
    }

    [Fact]
    public void ComputeRating_PullsFeaturesFromEquipmentAndElectronicsAndSafetyLists()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Listing With Equipment Lists",
            SourceUrl = "https://example.com/listing/lists",
            Source = "test",
            Description = "",
            Equipment = new List<string> { "Furler", "Spare parts kit" },
            Electronics = new List<string> { "Radar", "AIS Transponder" },
            Safety = new List<string> { "EPIRB", "Liferaft" },
        };

        var rating = _sut.ComputeRating(listing);

        rating.HasFurlingJib.Should().BeTrue("Equipment list contains 'Furler'");
        rating.HasSparePartsKit.Should().BeTrue("Equipment list contains 'spare parts'");
        rating.HasRadar.Should().BeTrue("Electronics list contains 'Radar'");
        rating.HasAIS.Should().BeTrue("Electronics list contains 'AIS Transponder'");
        rating.HasEPIRB.Should().BeTrue("Safety list contains 'EPIRB'");
        rating.HasLiferaft.Should().BeTrue("Safety list contains 'Liferaft'");
    }

    [Fact]
    public void ComputeRating_RatingDate_AndLastUpdatedDate_AreSet()
    {
        var listing = MinimalListing();

        var before = DateTime.UtcNow;
        var rating = _sut.ComputeRating(listing);
        var after = DateTime.UtcNow;

        rating.RatingDate.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        rating.LastUpdatedDate.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }
}
