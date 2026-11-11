using Moq;
using SailNexus.DTOs.Location;
using SailNexus.Jobs;
using SailNexus.Models.Listings;
using SailNexus.Services.Location;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for GeocodingBackgroundJob
/// </summary>
public class GeocodingBackgroundJobTests : TestBase
{
    private readonly Mock<IGeocodingService> _mockGeocodingService;
    private readonly Mock<ILogger<GeocodingBackgroundJob>> _mockLogger;
    private readonly GeocodingBackgroundJob _sut;

    public GeocodingBackgroundJobTests()
    {
        _mockGeocodingService = new Mock<IGeocodingService>();
        _mockLogger = CreateMockLogger<GeocodingBackgroundJob>();

        _sut = new GeocodingBackgroundJob(
            DbContext,
            _mockGeocodingService.Object,
            _mockLogger.Object
        );
    }

    #region GeocodeBoatsWithMissingCoordinatesAsync Tests

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithNoBoatsNeedingGeocoding_ShouldReturnEarly()
    {
        // Arrange - no boats in database

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "No boats found needing geocoding");
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithBoatsMissingCoordinates_ShouldGeocodeThemAll()
    {
        var boat1 = CreateBoatWithoutCoordinates(1, "Miami", "FL");
        var boat2 = CreateBoatWithoutCoordinates(2, "Tampa", "FL");
        await DbContext.BoatListings.AddRangeAsync(boat1, boat2);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Miami", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.7617m, Longitude = -80.1918m });
        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Tampa", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9506m, Longitude = -82.4572m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Exactly(2));

        var geocodedBoat1 = await DbContext.BoatListings.FindAsync(1);
        Assert.True(geocodedBoat1 is not null, "Boat 1 should still exist in DB after geocoding pass");
        Assert.True(geocodedBoat1!.Latitude == 25.7617m,
            $"Boat 1 latitude should be persisted from geocoding result; expected 25.7617 but was {geocodedBoat1.Latitude}");
        Assert.True(geocodedBoat1.Longitude == -80.1918m,
            $"Boat 1 longitude should be persisted from geocoding result; expected -80.1918 but was {geocodedBoat1.Longitude}");

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "2 successful");
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WhenGeocodingFails_ShouldContinueWithOtherBoats()
    {
        var boat1 = CreateBoatWithoutCoordinates(1, "InvalidCity", "XX");
        var boat2 = CreateBoatWithoutCoordinates(2, "Tampa", "FL");
        await DbContext.BoatListings.AddRangeAsync(boat1, boat2);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("InvalidCity", "XX", "USA"))
            .ReturnsAsync((GeocodingResult?)null); // Geocoding fails
        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Tampa", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9506m, Longitude = -82.4572m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "1 successful, 1 failed");
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WhenGeocodingThrows_ShouldContinueWithOtherBoats()
    {
        var boat1 = CreateBoatWithoutCoordinates(1, "Miami", "FL");
        var boat2 = CreateBoatWithoutCoordinates(2, "Tampa", "FL");
        await DbContext.BoatListings.AddRangeAsync(boat1, boat2);
        await DbContext.SaveChangesAsync();

        var callCount = 0;
        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 1)
                    throw new Exception("Geocoding service timeout");
                return Task.FromResult<GeocodingResult?>(new GeocodingResult { Latitude = 27.9506m, Longitude = -82.4572m });
            });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Error geocoding boat");
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "1 successful, 1 failed");
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_ShouldRespectBatchSize()
    {
        for (int i = 1; i <= 100; i++)
        {
            var boat = CreateBoatWithoutCoordinates(i, $"City{i}", "FL");
            await DbContext.BoatListings.AddAsync(boat);
        }
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.0m, Longitude = -80.0m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync(batchSize: 25);

        // Assert - should only process 25 boats
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Exactly(25));
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_ShouldSkipBoatsWithCoordinates()
    {
        var boatWithCoords = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatWithCoords.City = "Miami";
        boatWithCoords.State = "FL";
        boatWithCoords.Latitude = 25.7617m;
        boatWithCoords.Longitude = -80.1918m;
        boatWithCoords.IsActive = true;

        var boatWithoutCoords = CreateBoatWithoutCoordinates(2, "Tampa", "FL");

        await DbContext.BoatListings.AddRangeAsync(boatWithCoords, boatWithoutCoords);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Tampa", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9506m, Longitude = -82.4572m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - should only geocode the one without coordinates
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Tampa", "FL", "USA"),
            Times.Once);
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Miami", It.IsAny<string?>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_ShouldSkipInactiveBoats()
    {
        var inactiveBoat = CreateBoatWithoutCoordinates(1, "Miami", "FL");
        inactiveBoat.IsActive = false;

        var activeBoat = CreateBoatWithoutCoordinates(2, "Tampa", "FL");

        await DbContext.BoatListings.AddRangeAsync(inactiveBoat, activeBoat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Tampa", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9506m, Longitude = -82.4572m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - should only geocode the active boat
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Tampa", "FL", "USA"),
            Times.Once);
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Miami", It.IsAny<string?>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_ShouldPrioritizeRecentlyUpdated()
    {
        // Arrange - create boats with different update times
        var oldBoat = CreateBoatWithoutCoordinates(1, "OldCity", "FL");
        oldBoat.LastUpdatedDate = DateTime.UtcNow.AddDays(-30);

        var newBoat = CreateBoatWithoutCoordinates(2, "NewCity", "FL");
        newBoat.LastUpdatedDate = DateTime.UtcNow;

        await DbContext.BoatListings.AddRangeAsync(oldBoat, newBoat);
        await DbContext.SaveChangesAsync();

        var geocodedCities = new List<string>();
        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()))
            .Callback<string?, string?, string>((city, state, country) => geocodedCities.Add(city ?? ""))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.0m, Longitude = -80.0m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync(batchSize: 1);

        // Assert - should process the more recently updated boat first
        Assert.True(geocodedCities.Count == 1,
            $"With batchSize=1, exactly one boat should be geocoded but got {geocodedCities.Count}: [{string.Join(",", geocodedCities)}]");
        Assert.True(geocodedCities[0] == "NewCity",
            $"Recently-updated boat should be prioritized; expected 'NewCity' but got '{geocodedCities[0]}' (oldest-first ordering bug?)");
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithBoatsHavingOnlyCityOrState_ShouldGeocodeAll()
    {
        var boatWithOnlyCity = CreateBoatWithoutCoordinates(1, "Miami", null!);
        boatWithOnlyCity.State = null;

        var boatWithOnlyState = CreateBoatWithoutCoordinates(2, null!, "FL");
        boatWithOnlyState.City = null;

        await DbContext.BoatListings.AddRangeAsync(boatWithOnlyCity, boatWithOnlyState);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.0m, Longitude = -80.0m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - should geocode both boats
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithBoatHavingZeroCoordinates_ShouldGeocode()
    {
        var boatWithZeroCoords = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatWithZeroCoords.City = "Miami";
        boatWithZeroCoords.State = "FL";
        boatWithZeroCoords.Latitude = 0m;
        boatWithZeroCoords.Longitude = 0m;
        boatWithZeroCoords.IsActive = true;

        await DbContext.BoatListings.AddAsync(boatWithZeroCoords);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Miami", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.7617m, Longitude = -80.1918m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - boats with zero coordinates should be geocoded
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Miami", "FL", "USA"),
            Times.Once);
    }

    #endregion

    #region GeocodeBoatAsync Tests

    [Fact]
    public async Task GeocodeBoatAsync_WhenBoatNotFound_ShouldReturnEarly()
    {
        // Arrange - no boat in database

        await _sut.GeocodeBoatAsync(999);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Boat 999 not found");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WhenBoatAlreadyHasCoordinates_ShouldSkip()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "Miami";
        boat.State = "FL";
        boat.Latitude = 25.7617m;
        boat.Longitude = -80.1918m;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        await _sut.GeocodeBoatAsync(1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "already has coordinates");
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithForceRefresh_ShouldRegeocodeEvenWithCoordinates()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "Miami";
        boat.State = "FL";
        boat.Latitude = 25.0m; // Old/wrong coordinates
        boat.Longitude = -80.0m;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Miami", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.7617m, Longitude = -80.1918m });

        await _sut.GeocodeBoatAsync(1, forceRefresh: true);

        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Miami", "FL", "USA"),
            Times.Once);

        var updatedBoat = await DbContext.BoatListings.FindAsync(1);
        Assert.True(updatedBoat is not null, "Boat 1 should remain in DB after force-refresh geocoding");
        Assert.True(updatedBoat!.Latitude == 25.7617m,
            $"forceRefresh should overwrite stale latitude; expected 25.7617 but was {updatedBoat.Latitude}");
        Assert.True(updatedBoat.Longitude == -80.1918m,
            $"forceRefresh should overwrite stale longitude; expected -80.1918 but was {updatedBoat.Longitude}");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WhenBoatHasNoCityOrState_ShouldSkip()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = null;
        boat.State = null;
        boat.Latitude = null;
        boat.Longitude = null;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        await _sut.GeocodeBoatAsync(1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "has no city/state to geocode");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WhenGeocodingSucceeds_ShouldUpdateCoordinates()
    {
        var boat = CreateBoatWithoutCoordinates(1, "Miami", "FL");
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Miami", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.7617m, Longitude = -80.1918m });

        await _sut.GeocodeBoatAsync(1);

        var updatedBoat = await DbContext.BoatListings.FindAsync(1);
        Assert.True(updatedBoat is not null, "Boat 1 should still exist after successful geocoding");
        Assert.True(updatedBoat!.Latitude == 25.7617m,
            $"Latitude should be persisted from geocoding result; expected 25.7617 but was {updatedBoat.Latitude}");
        Assert.True(updatedBoat.Longitude == -80.1918m,
            $"Longitude should be persisted from geocoding result; expected -80.1918 but was {updatedBoat.Longitude}");
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Successfully geocoded boat");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WhenGeocodingFails_ShouldLogWarning()
    {
        var boat = CreateBoatWithoutCoordinates(1, "InvalidPlace", "XX");
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("InvalidPlace", "XX", "USA"))
            .ReturnsAsync((GeocodingResult?)null);

        await _sut.GeocodeBoatAsync(1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Failed to geocode boat");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithCountrySpecified_ShouldUseIt()
    {
        var boat = CreateBoatWithoutCoordinates(1, "Vancouver", "BC");
        boat.Country = "Canada";
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Vancouver", "BC", "Canada"))
            .ReturnsAsync(new GeocodingResult { Latitude = 49.2827m, Longitude = -123.1207m });

        await _sut.GeocodeBoatAsync(1);

        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Vancouver", "BC", "Canada"),
            Times.Once);
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithOnlyCity_ShouldGeocode()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "Seattle";
        boat.State = null;
        boat.Latitude = null;
        boat.Longitude = null;
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Seattle", null, "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 47.6062m, Longitude = -122.3321m });

        await _sut.GeocodeBoatAsync(1);

        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Seattle", null, "USA"),
            Times.Once);

        var updatedBoat = await DbContext.BoatListings.FindAsync(1);
        Assert.True(updatedBoat is not null, "Boat 1 should still exist after city-only geocoding");
        Assert.True(updatedBoat!.Latitude == 47.6062m,
            $"Seattle latitude should be persisted with state=null; expected 47.6062 but was {updatedBoat.Latitude}");
        Assert.True(updatedBoat.Longitude == -122.3321m,
            $"Seattle longitude should be persisted with state=null; expected -122.3321 but was {updatedBoat.Longitude}");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithOnlyState_ShouldGeocode()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = null;
        boat.State = "FL";
        boat.Latitude = null;
        boat.Longitude = null;
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(null, "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9944m, Longitude = -81.7603m });

        await _sut.GeocodeBoatAsync(1);

        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(null, "FL", "USA"),
            Times.Once);

        var updatedBoat = await DbContext.BoatListings.FindAsync(1);
        Assert.True(updatedBoat is not null, "Boat 1 should still exist after state-only geocoding");
        Assert.True(updatedBoat!.Latitude == 27.9944m,
            $"FL centroid latitude should be persisted with city=null; expected 27.9944 but was {updatedBoat.Latitude}");
        Assert.True(updatedBoat.Longitude == -81.7603m,
            $"FL centroid longitude should be persisted with city=null; expected -81.7603 but was {updatedBoat.Longitude}");
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithZeroCoordinates_ShouldGeocode()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "Miami";
        boat.State = "FL";
        boat.Latitude = 0m;
        boat.Longitude = 0m;
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Miami", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.7617m, Longitude = -80.1918m });

        await _sut.GeocodeBoatAsync(1);

        // Assert - boats with zero coordinates should be geocoded (they count as missing)
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Miami", "FL", "USA"),
            Times.Once);

        var updatedBoat = await DbContext.BoatListings.FindAsync(1);
        Assert.True(updatedBoat is not null, "Boat 1 should still exist after zero-coord geocoding");
        Assert.True(updatedBoat!.Latitude == 25.7617m,
            $"Zero coordinates should be treated as missing and overwritten; expected 25.7617 but was {updatedBoat.Latitude}");
        Assert.True(updatedBoat.Longitude == -80.1918m,
            $"Zero coordinates should be treated as missing and overwritten; expected -80.1918 but was {updatedBoat.Longitude}");
    }

    [Fact]
    public async Task GeocodeBoatAsync_DefaultsToUSAWhenNoCountry()
    {
        var boat = CreateBoatWithoutCoordinates(1, "Boston", "MA");
        boat.Country = null;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("Boston", "MA", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 42.3601m, Longitude = -71.0589m });

        await _sut.GeocodeBoatAsync(1);

        // Assert - should use "USA" as default country
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("Boston", "MA", "USA"),
            Times.Once);
    }

    #endregion

    #region GetGeocodingStatsAsync Tests

    [Fact]
    public async Task GetGeocodingStatsAsync_WithNoBoats_ShouldReturnZeroCounts()
    {
        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 0, $"Empty DB should report 0 boats needing geocoding but reported {missingCount}");
        Assert.True(totalActive == 0, $"Empty DB should report 0 active boats but reported {totalActive}");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_WithMixedBoats_ShouldReturnCorrectCounts()
    {
        var boatWithCoords = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatWithCoords.City = "Miami";
        boatWithCoords.State = "FL";
        boatWithCoords.Latitude = 25.7617m;
        boatWithCoords.Longitude = -80.1918m;
        boatWithCoords.IsActive = true;

        var boatWithoutCoords = CreateBoatWithoutCoordinates(2, "Tampa", "FL");

        var inactiveBoat = CreateBoatWithoutCoordinates(3, "Orlando", "FL");
        inactiveBoat.IsActive = false;

        await DbContext.BoatListings.AddRangeAsync(boatWithCoords, boatWithoutCoords, inactiveBoat);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 1,
            $"Only the active boat without coords should count as missing; expected 1 but got {missingCount} (inactive boats must be excluded)");
        Assert.True(totalActive == 2,
            $"Both active boats (with and without coords) should count toward total; expected 2 but got {totalActive}");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_ShouldCountZeroCoordinatesAsMissing()
    {
        var boatWithZeroCoords = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatWithZeroCoords.City = "Miami";
        boatWithZeroCoords.State = "FL";
        boatWithZeroCoords.Latitude = 0m;
        boatWithZeroCoords.Longitude = 0m;
        boatWithZeroCoords.IsActive = true;

        await DbContext.BoatListings.AddAsync(boatWithZeroCoords);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 1,
            $"Boat with (0,0) coordinates must count as missing (sentinel value); expected 1 but got {missingCount}");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_ShouldNotCountBoatsWithoutLocation()
    {
        // Arrange - boat has no city/state, so it can't be geocoded anyway
        var boatNoLocation = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatNoLocation.City = null;
        boatNoLocation.State = null;
        boatNoLocation.Latitude = null;
        boatNoLocation.Longitude = null;
        boatNoLocation.IsActive = true;

        await DbContext.BoatListings.AddAsync(boatNoLocation);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 0,
            $"Boat with no city/state cannot be geocoded so must not count as missing; expected 0 but got {missingCount}");
        Assert.True(totalActive == 1,
            $"Active boat should still count in total even if ungeocodable; expected 1 but got {totalActive}");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_ShouldCountBoatsWithOnlyCityOrState()
    {
        var boatWithOnlyCity = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boatWithOnlyCity.City = "Miami";
        boatWithOnlyCity.State = null;
        boatWithOnlyCity.Latitude = null;
        boatWithOnlyCity.Longitude = null;
        boatWithOnlyCity.IsActive = true;

        var boatWithOnlyState = TestFixtures.CreateTestBoatListing(2, "Beneteau", 85000m);
        boatWithOnlyState.City = null;
        boatWithOnlyState.State = "FL";
        boatWithOnlyState.Latitude = null;
        boatWithOnlyState.Longitude = null;
        boatWithOnlyState.IsActive = true;

        await DbContext.BoatListings.AddRangeAsync(boatWithOnlyCity, boatWithOnlyState);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 2,
            $"Both partial-location boats (city-only and state-only) need geocoding; expected 2 but got {missingCount}");
        Assert.True(totalActive == 2,
            $"Both partial-location boats are active; expected total 2 but got {totalActive}");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_ShouldNotCountInactiveBoats()
    {
        var activeBoat = CreateBoatWithoutCoordinates(1, "Miami", "FL");
        var inactiveBoat = CreateBoatWithoutCoordinates(2, "Tampa", "FL");
        inactiveBoat.IsActive = false;

        await DbContext.BoatListings.AddRangeAsync(activeBoat, inactiveBoat);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 1,
            $"Only the active boat without coords should count as missing; expected 1 but got {missingCount} (inactive boat leaked into stats)");
        Assert.True(totalActive == 1,
            $"Only the active boat should count toward total; expected 1 but got {totalActive} (IsActive filter not applied)");
    }

    [Fact]
    public async Task GetGeocodingStatsAsync_WithAllBoatsGeocoded_ShouldReturnZeroMissing()
    {
        var boat1 = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat1.City = "Miami";
        boat1.State = "FL";
        boat1.Latitude = 25.7617m;
        boat1.Longitude = -80.1918m;
        boat1.IsActive = true;

        var boat2 = TestFixtures.CreateTestBoatListing(2, "Beneteau", 85000m);
        boat2.City = "Tampa";
        boat2.State = "FL";
        boat2.Latitude = 27.9506m;
        boat2.Longitude = -82.4572m;
        boat2.IsActive = true;

        await DbContext.BoatListings.AddRangeAsync(boat1, boat2);
        await DbContext.SaveChangesAsync();

        var (missingCount, totalActive) = await _sut.GetGeocodingStatsAsync();

        Assert.True(missingCount == 0,
            $"With every active boat already geocoded, missing count should be 0 but was {missingCount}");
        Assert.True(totalActive == 2,
            $"Both fully-geocoded boats are active; expected total 2 but got {totalActive}");
    }

    #endregion

    #region Edge Cases and Error Handling Tests

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithDefaultBatchSize_ShouldUse50()
    {
        // Arrange - add more than 50 boats
        for (int i = 1; i <= 60; i++)
        {
            var boat = CreateBoatWithoutCoordinates(i, $"City{i}", "FL");
            await DbContext.BoatListings.AddAsync(boat);
        }
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()))
            .ReturnsAsync(new GeocodingResult { Latitude = 25.0m, Longitude = -80.0m });

        // Act - call with default batch size
        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - default batch size is 50
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string>()),
            Times.Exactly(50));
    }

    [Fact]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync_WithEmptyCity_ShouldStillGeocode()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "";  // Empty but not null
        boat.State = "FL";
        boat.Latitude = null;
        boat.Longitude = null;
        boat.IsActive = true;

        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9944m, Longitude = -81.7603m });

        await _sut.GeocodeBoatsWithMissingCoordinatesAsync();

        // Assert - empty city with valid state should still trigger geocoding
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync(It.IsAny<string?>(), "FL", It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task GeocodeBoatAsync_WithEmptyCity_ShouldNotSkip()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.City = "";  // Empty but not null
        boat.State = "FL";
        boat.Latitude = null;
        boat.Longitude = null;
        boat.IsActive = true;

        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        _mockGeocodingService
            .Setup(x => x.GeocodeAddressAsync("", "FL", "USA"))
            .ReturnsAsync(new GeocodingResult { Latitude = 27.9944m, Longitude = -81.7603m });

        await _sut.GeocodeBoatAsync(1);

        // Assert - empty city with state should still geocode
        _mockGeocodingService.Verify(
            x => x.GeocodeAddressAsync("", "FL", "USA"),
            Times.Once);
    }

    #endregion

    #region Helper Methods

    private BoatListing CreateBoatWithoutCoordinates(int id, string city, string state)
    {
        var boat = TestFixtures.CreateTestBoatListing(id, "Catalina", 75000m + id * 1000);
        boat.City = city;
        boat.State = state;
        boat.Latitude = null;
        boat.Longitude = null;
        boat.IsActive = true;
        boat.LastUpdatedDate = DateTime.UtcNow.AddMinutes(-id);
        return boat;
    }

    #endregion
}
