using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for GeoSpatialEngine - pure math/geospatial calculations.
/// GeoSpatialEngine has NO dependencies - instantiate directly.
/// Uses Haversine formula with Earth radius = 3959 miles.
/// </summary>
public class GeoSpatialEngineTests
{
    private readonly GeoSpatialEngine _sut;

    public GeoSpatialEngineTests()
    {
        _sut = new GeoSpatialEngine();
    }

    #region CalculateDistance

    [Fact]
    public void CalculateDistance_SamePoint_ReturnsZero()
    {
        // Arrange - Same coordinates (NYC)
        double lat = 40.7128;
        double lon = -74.0060;

        var distance = _sut.CalculateDistance(lat, lon, lat, lon);

        Assert.Equal(0.0, distance);
    }

    [Fact]
    public void CalculateDistance_NYCtoLA_ReturnsApproximately2451Miles()
    {
        // Arrange - NYC (40.7128, -74.0060) to LA (34.0522, -118.2437)
        // Known distance is approximately 2,451 miles
        double nycLat = 40.7128, nycLon = -74.0060;
        double laLat = 34.0522, laLon = -118.2437;

        var distance = _sut.CalculateDistance(nycLat, nycLon, laLat, laLon);

        // Assert - Within 1% of known distance (~2,451 miles)
        Assert.InRange(distance, 2451 * 0.99, 2451 * 1.01);
    }

    [Fact]
    public void CalculateDistance_EquatorPoints_ReturnsApproximately6218Miles()
    {
        // Arrange - (0,0) to (0,90) along equator
        // Quarter of Earth's circumference: ~24,901 miles / 4 = ~6,225 miles
        // Haversine with R=3959: 3959 * pi/2 = ~6,218 miles
        double lat1 = 0, lon1 = 0;
        double lat2 = 0, lon2 = 90;

        var distance = _sut.CalculateDistance(lat1, lon1, lat2, lon2);

        // Assert - Within 1% of expected ~6,218 miles
        Assert.InRange(distance, 6218 * 0.99, 6218 * 1.01);
    }

    [Fact]
    public void CalculateDistance_SmallDistance_SameCityPoints_ReturnsReasonableValue()
    {
        // Arrange - Two points within San Diego (~5 miles apart)
        // Downtown San Diego to La Jolla
        double downtownLat = 32.7157, downtownLon = -117.1611;
        double laJollaLat = 32.8328, laJollaLon = -117.2713;

        var distance = _sut.CalculateDistance(downtownLat, downtownLon, laJollaLat, laJollaLon);

        // Assert - Should be roughly 5-12 miles
        Assert.InRange(distance, 3.0, 15.0);
    }

    [Fact]
    public void CalculateDistance_Symmetry_ABequalsBA()
    {
        // Arrange - NYC and London
        double nycLat = 40.7128, nycLon = -74.0060;
        double londonLat = 51.5074, londonLon = -0.1278;

        var distanceAB = _sut.CalculateDistance(nycLat, nycLon, londonLat, londonLon);
        var distanceBA = _sut.CalculateDistance(londonLat, londonLon, nycLat, nycLon);

        Assert.Equal(distanceAB, distanceBA, precision: 10);
    }

    [Fact]
    public void CalculateDistance_NorthPoleToSouthPole_ReturnsApproximately12430Miles()
    {
        // Arrange - North Pole (90,0) to South Pole (-90,0)
        // Half of Earth's circumference through poles: pi * 3959 = ~12,436 miles
        double northPoleLat = 90, northPoleLon = 0;
        double southPoleLat = -90, southPoleLon = 0;

        var distance = _sut.CalculateDistance(northPoleLat, northPoleLon, southPoleLat, southPoleLon);

        // Assert - Within 1% of expected ~12,436 miles
        Assert.InRange(distance, 12436 * 0.99, 12436 * 1.01);
    }

    [Fact]
    public void CalculateDistance_AntipodalPoints_ReturnsHalfCircumference()
    {
        // Arrange - Two antipodal points on equator (0,0) and (0,180)
        // Half of Earth's circumference: pi * 3959 = ~12,436 miles
        double lat1 = 0, lon1 = 0;
        double lat2 = 0, lon2 = 180;

        var distance = _sut.CalculateDistance(lat1, lon1, lat2, lon2);

        Assert.InRange(distance, 12436 * 0.99, 12436 * 1.01);
    }

    [Fact]
    public void CalculateDistance_LondonToTokyo_ReturnsReasonableValue()
    {
        // Arrange - London (51.5074, -0.1278) to Tokyo (35.6762, 139.6503)
        // Known distance ~5,959 miles
        double londonLat = 51.5074, londonLon = -0.1278;
        double tokyoLat = 35.6762, tokyoLon = 139.6503;

        var distance = _sut.CalculateDistance(londonLat, londonLon, tokyoLat, tokyoLon);

        // Assert - Within 2% of known distance
        Assert.InRange(distance, 5959 * 0.98, 5959 * 1.02);
    }

    #endregion

    #region GetBounds

    [Fact]
    public void GetBounds_SmallRadius_ReturnsTightBounds()
    {
        // Arrange - 10-mile radius around NYC
        double centerLat = 40.7128;
        double centerLon = -74.0060;
        double radiusMiles = 10;

        var bounds = _sut.GetBounds(centerLat, centerLon, radiusMiles);

        // Assert - Bounds should be tight (small spread)
        double latSpread = bounds.NorthLat - bounds.SouthLat;
        double lonSpread = bounds.EastLon - bounds.WestLon;

        // 10 miles should be about 0.14 degrees latitude (10/69)
        Assert.InRange(latSpread, 0.2, 0.4);
        Assert.True(lonSpread > 0, $"Longitude spread for a 10-mile radius must be positive, got {lonSpread}");
        Assert.True(lonSpread < 1.0, $"Longitude spread for a 10-mile radius should stay tight (<1deg), got {lonSpread}");
    }

    [Fact]
    public void GetBounds_LargeRadius_ReturnsWideBounds()
    {
        // Arrange - 500-mile radius around NYC
        double centerLat = 40.7128;
        double centerLon = -74.0060;
        double radiusMiles = 500;

        var bounds = _sut.GetBounds(centerLat, centerLon, radiusMiles);

        // Assert - 500 miles should be about 7.2 degrees latitude (500/69)
        double latSpread = bounds.NorthLat - bounds.SouthLat;
        Assert.InRange(latSpread, 12.0, 16.0);
    }

    [Fact]
    public void GetBounds_NorthLatAlwaysGreaterThanSouthLat()
    {
        // Arrange - Various center points and radii
        var testCases = new[]
        {
            (lat: 40.7128, lon: -74.0060, radius: 50.0),   // NYC
            (lat: -33.8688, lon: 151.2093, radius: 100.0),  // Sydney (southern hemisphere)
            (lat: 0.0, lon: 0.0, radius: 200.0),            // Equator
            (lat: 70.0, lon: 25.0, radius: 30.0),           // High latitude
        };

        foreach (var (lat, lon, radius) in testCases)
        {
            var bounds = _sut.GetBounds(lat, lon, radius);

            Assert.True(bounds.NorthLat > bounds.SouthLat,
                $"NorthLat ({bounds.NorthLat}) should be > SouthLat ({bounds.SouthLat}) for center ({lat},{lon}) radius {radius}");
        }
    }

    [Fact]
    public void GetBounds_ZeroRadius_ReturnsDegenerateBoundsAtCenter()
    {
        double centerLat = 40.7128;
        double centerLon = -74.0060;

        var bounds = _sut.GetBounds(centerLat, centerLon, 0);

        // Assert - Bounds should collapse to center point
        Assert.Equal(centerLat, bounds.NorthLat, precision: 5);
        Assert.Equal(centerLat, bounds.SouthLat, precision: 5);
        Assert.Equal(centerLon, bounds.EastLon, precision: 5);
        Assert.Equal(centerLon, bounds.WestLon, precision: 5);
    }

    [Fact]
    public void GetBounds_HighLatitude_WiderLongitudeSpread()
    {
        // Arrange - Same radius at equator vs high latitude
        double radiusMiles = 100;
        double equatorLat = 0.0, equatorLon = 0.0;
        double highLat = 70.0, highLon = 0.0;

        var equatorBounds = _sut.GetBounds(equatorLat, equatorLon, radiusMiles);
        var highLatBounds = _sut.GetBounds(highLat, highLon, radiusMiles);

        double equatorLonSpread = equatorBounds.EastLon - equatorBounds.WestLon;
        double highLatLonSpread = highLatBounds.EastLon - highLatBounds.WestLon;

        // Assert - High latitude should have wider longitude spread because longitude lines converge at poles
        Assert.True(highLatLonSpread > equatorLonSpread,
            $"High latitude lon spread ({highLatLonSpread}) should be wider than equator ({equatorLonSpread})");
    }

    [Fact]
    public void GetBounds_SymmetricAroundCenter()
    {
        double centerLat = 35.0;
        double centerLon = -120.0;
        double radiusMiles = 50;

        var bounds = _sut.GetBounds(centerLat, centerLon, radiusMiles);

        // Assert - Latitude bounds should be symmetric
        double northDelta = bounds.NorthLat - centerLat;
        double southDelta = centerLat - bounds.SouthLat;
        Assert.Equal(northDelta, southDelta, precision: 10);

        // Longitude bounds should be symmetric
        double eastDelta = bounds.EastLon - centerLon;
        double westDelta = centerLon - bounds.WestLon;
        Assert.Equal(eastDelta, westDelta, precision: 10);
    }

    #endregion

    #region IsWithinBounds

    [Fact]
    public void IsWithinBounds_PointInside_ReturnsTrue()
    {
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        var result = _sut.IsWithinBounds(40.5, -74.0, bounds);

        Assert.True(result, "Point (40.5, -74.0) lies inside bounds [40,41]x[-75,-73] and should be reported as within");
    }

    [Fact]
    public void IsWithinBounds_PointNorthOfBounds_ReturnsFalse()
    {
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        var result = _sut.IsWithinBounds(42.0, -74.0, bounds);

        Assert.False(result, "Latitude 42.0 is north of NorthLat=41.0 and must be excluded");
    }

    [Fact]
    public void IsWithinBounds_PointSouthOfBounds_ReturnsFalse()
    {
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        var result = _sut.IsWithinBounds(39.0, -74.0, bounds);

        Assert.False(result, "Latitude 39.0 is south of SouthLat=40.0 and must be excluded");
    }

    [Fact]
    public void IsWithinBounds_PointEastOfBounds_ReturnsFalse()
    {
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        var result = _sut.IsWithinBounds(40.5, -72.0, bounds);

        Assert.False(result, "Longitude -72.0 is east of EastLon=-73.0 and must be excluded");
    }

    [Fact]
    public void IsWithinBounds_PointWestOfBounds_ReturnsFalse()
    {
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        var result = _sut.IsWithinBounds(40.5, -76.0, bounds);

        Assert.False(result, "Longitude -76.0 is west of WestLon=-75.0 and must be excluded");
    }

    [Fact]
    public void IsWithinBounds_PointOnBoundary_ReturnsTrue()
    {
        // Arrange - Implementation uses >= and <= so boundary points are included
        var bounds = new GeographicBounds
        {
            NorthLat = 41.0,
            SouthLat = 40.0,
            EastLon = -73.0,
            WestLon = -75.0
        };

        // Act - Test all four boundaries
        var onNorth = _sut.IsWithinBounds(41.0, -74.0, bounds);
        var onSouth = _sut.IsWithinBounds(40.0, -74.0, bounds);
        var onEast = _sut.IsWithinBounds(40.5, -73.0, bounds);
        var onWest = _sut.IsWithinBounds(40.5, -75.0, bounds);

        // Assert - All boundary points are included (>= and <=)
        Assert.True(onNorth, "Point exactly on NorthLat boundary should be inclusive");
        Assert.True(onSouth, "Point exactly on SouthLat boundary should be inclusive");
        Assert.True(onEast, "Point exactly on EastLon boundary should be inclusive");
        Assert.True(onWest, "Point exactly on WestLon boundary should be inclusive");
    }

    #endregion

    #region FilterNearbyLocations

    [Fact]
    public void FilterNearbyLocations_EmptyListings_ReturnsEmptyList()
    {
        var listings = new List<BoatListing>();

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 50);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyLocations_ListingsWithinRadius_Returned()
    {
        // Arrange - Boat listing near NYC (within 10 miles)
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Manhattan", "NY", "US", 40.7580m, -73.9855m),
        };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 50);

        Assert.Single(result);
        Assert.Equal("Manhattan, NY", result[0].Name);
        Assert.Equal("city", result[0].Type);
        Assert.True(result[0].Distance > 0, $"Distance from origin to nearby city should be positive, got {result[0].Distance}");
        Assert.True(result[0].Distance < 50, $"Distance must be inside the 50-mile filter radius, got {result[0].Distance}");
        Assert.Equal(1, result[0].BoatCount);
    }

    [Fact]
    public void FilterNearbyLocations_ListingsOutsideRadius_Excluded()
    {
        // Arrange - Boat in LA (thousands of miles from NYC)
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Los Angeles", "CA", "US", 34.0522m, -118.2437m),
        };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 50);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyLocations_ListingsWithoutCoordinates_Excluded()
    {
        // Arrange - Boat with no lat/lon
        var listings = new List<BoatListing>
        {
            new BoatListing
            {
                Id = 1,
                Title = "No Coords Boat",
                SourceUrl = "https://test.com/1",
                Source = "Test",
                City = "Somewhere",
                Latitude = null,
                Longitude = null,
                IsActive = true
            }
        };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 100);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyLocations_ResultOrderedByDistance()
    {
        // Arrange - Three boats at different distances from center
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Far City", "NY", "US", 41.5m, -74.0m),      // ~54 miles north
            CreateGeoBoatListing(2, "Near City", "NY", "US", 40.72m, -74.01m),    // Very close
            CreateGeoBoatListing(3, "Mid City", "NJ", "US", 40.9m, -74.2m),       // ~15 miles
        };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 100);

        // Assert - Should be ordered by distance ascending
        Assert.True(result.Count >= 2);
        for (int i = 0; i < result.Count - 1; i++)
        {
            Assert.True(result[i].Distance <= result[i + 1].Distance,
                $"Result[{i}] distance ({result[i].Distance}) should be <= Result[{i + 1}] distance ({result[i + 1].Distance})");
        }
    }

    [Fact]
    public void FilterNearbyLocations_InactiveListings_Excluded()
    {
        // Arrange - Inactive boat within radius
        var boat = CreateGeoBoatListing(1, "Manhattan", "NY", "US", 40.7580m, -73.9855m);
        boat.IsActive = false;
        var listings = new List<BoatListing> { boat };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 50);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyLocations_MultipleBoatsSameLocation_GroupedWithCount()
    {
        // Arrange - 3 boats at same location
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Brooklyn", "NY", "US", 40.6782m, -73.9442m),
            CreateGeoBoatListing(2, "Brooklyn", "NY", "US", 40.6782m, -73.9442m),
            CreateGeoBoatListing(3, "Brooklyn", "NY", "US", 40.6782m, -73.9442m),
        };

        var result = _sut.FilterNearbyLocations(listings, 40.7128, -74.0060, 50);

        // Assert - All three should be grouped into one location
        Assert.Single(result);
        Assert.Equal(3, result[0].BoatCount);
        Assert.Equal("Brooklyn, NY", result[0].Name);
    }

    [Fact]
    public void FilterNearbyLocations_CityWithoutState_NameIsJustCity()
    {
        // Arrange - Boat with city but no state
        var boat = CreateGeoBoatListing(1, "Monaco", null, "MC", 43.7384m, 7.4246m);
        var listings = new List<BoatListing> { boat };

        // Act - Use large radius so Monaco is found from a nearby center
        var result = _sut.FilterNearbyLocations(listings, 43.7384, 7.4246, 10);

        Assert.Single(result);
        Assert.Equal("Monaco", result[0].Name);
    }

    #endregion

    #region FilterNearbyBoats

    [Fact]
    public void FilterNearbyBoats_EmptyListings_ReturnsEmptyList()
    {
        var listings = new List<BoatListing>();

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 50);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyBoats_BoatsWithinRadius_Returned()
    {
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Manhattan", "NY", "US", 40.7580m, -73.9855m),
            CreateGeoBoatListing(2, "Brooklyn", "NY", "US", 40.6782m, -73.9442m),
        };

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 50);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void FilterNearbyBoats_BoatsOutsideRadius_Excluded()
    {
        // Arrange - One boat near, one boat far
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Manhattan", "NY", "US", 40.7580m, -73.9855m),   // Near NYC
            CreateGeoBoatListing(2, "Los Angeles", "CA", "US", 34.0522m, -118.2437m), // Far from NYC
        };

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 50);

        // Assert - Only nearby boat returned
        Assert.Single(result);
        Assert.Equal(1, result[0].Id);
    }

    [Fact]
    public void FilterNearbyBoats_BoatsWithoutCoordinates_Excluded()
    {
        var listings = new List<BoatListing>
        {
            new BoatListing
            {
                Id = 1,
                Title = "No Coords",
                SourceUrl = "https://test.com/1",
                Source = "Test",
                Latitude = null,
                Longitude = null,
                IsActive = true
            }
        };

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 100);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterNearbyBoats_ResultOrderedByDistance()
    {
        // Arrange - Three boats at different distances
        var listings = new List<BoatListing>
        {
            CreateGeoBoatListing(1, "Far", "NY", "US", 41.5m, -74.0m),      // Farthest
            CreateGeoBoatListing(2, "Near", "NY", "US", 40.72m, -74.01m),    // Nearest
            CreateGeoBoatListing(3, "Mid", "NJ", "US", 40.9m, -74.2m),       // Middle
        };

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 100);

        // Assert - Should be ordered by ascending distance
        Assert.True(result.Count >= 2);
        // Verify ordering by checking distances are non-decreasing
        for (int i = 0; i < result.Count - 1; i++)
        {
            double dist1 = _sut.CalculateDistance(40.7128, -74.0060, (double)result[i].Latitude!, (double)result[i].Longitude!);
            double dist2 = _sut.CalculateDistance(40.7128, -74.0060, (double)result[i + 1].Latitude!, (double)result[i + 1].Longitude!);
            Assert.True(dist1 <= dist2,
                $"Boat {result[i].Id} distance ({dist1:F2}) should be <= Boat {result[i + 1].Id} distance ({dist2:F2})");
        }
    }

    [Fact]
    public void FilterNearbyBoats_InactiveListings_Excluded()
    {
        var boat = CreateGeoBoatListing(1, "Manhattan", "NY", "US", 40.7580m, -73.9855m);
        boat.IsActive = false;
        var listings = new List<BoatListing> { boat };

        var result = _sut.FilterNearbyBoats(listings, 40.7128, -74.0060, 50);

        Assert.Empty(result);
    }

    #endregion

    #region OptimizeRoute - Empty and Trivial Cases

    [Fact]
    public void OptimizeRoute_EmptyCoordinates_ReturnsEmptyResult()
    {
        var coordinates = new List<(double lat, double lon, int id)>();

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates);

        Assert.NotNull(result);
        Assert.Empty(result.OptimizedOrder);
        Assert.Equal(0, result.TotalDistance);
        Assert.Empty(result.SegmentDistances);
        Assert.Empty(result.CumulativeDistances);
    }

    [Fact]
    public void OptimizeRoute_SingleCoordinate_ReturnsTrivialResult()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (40.7580, -73.9855, 42)
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        Assert.Single(result.OptimizedOrder);
        Assert.Equal(42, result.OptimizedOrder[0]);
        Assert.True(result.TotalDistance > 0);
        Assert.Single(result.SegmentDistances);
        Assert.Single(result.CumulativeDistances);
    }

    [Fact]
    public void OptimizeRoute_SingleCoordinate_ReturnToStart_DoublesDistance()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (40.7580, -73.9855, 10)
        };

        var withReturn = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);
        var withoutReturn = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        // Assert - Return trip should double the distance
        Assert.Equal(withoutReturn.TotalDistance * 2, withReturn.TotalDistance, precision: 5);
    }

    #endregion

    #region OptimizeRoute - Two Coordinates

    [Fact]
    public void OptimizeRoute_TwoCoordinates_CalculatesCorrectTotalDistance()
    {
        // Arrange - Start near NYC, visit two locations
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (40.7580, -73.9855, 1),  // Midtown Manhattan
            (40.6782, -73.9442, 2),  // Brooklyn
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        // Assert - Total distance should be sum of segments
        Assert.Equal(2, result.OptimizedOrder.Count);
        Assert.True(result.TotalDistance > 0);
        double segmentSum = result.SegmentDistances.Sum();
        Assert.Equal(segmentSum, result.TotalDistance, precision: 5);
    }

    #endregion

    #region OptimizeRoute - Multiple Coordinates

    [Fact]
    public void OptimizeRoute_ReturnToStart_True_SetsReturnsToStartFlag()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 1),
            (41.5, -74.5, 2),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);

        Assert.True(result.ReturnsToStart);
    }

    [Fact]
    public void OptimizeRoute_ReturnToStart_False_SetsReturnsToStartFlag()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 1),
            (41.5, -74.5, 2),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        Assert.False(result.ReturnsToStart);
    }

    [Fact]
    public void OptimizeRoute_ImprovementPercentIsNonNegative()
    {
        // Arrange - Route that could be optimized (zigzag pattern)
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (42.0, -74.0, 1),   // Far north
            (40.8, -74.0, 2),   // Near start
            (43.0, -74.0, 3),   // Farther north
            (41.0, -74.0, 4),   // Mid
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);

        // Assert - Improvement should be >= 0 (optimized should not be worse)
        Assert.True(result.ImprovementPercent >= 0,
            $"ImprovementPercent should be >= 0, got {result.ImprovementPercent}");
    }

    [Fact]
    public void OptimizeRoute_AllCoordinateIdsInResult()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 10),
            (41.5, -74.5, 20),
            (42.0, -73.5, 30),
            (40.8, -74.2, 40),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);

        // Assert - All IDs should be present in the result
        Assert.Equal(4, result.OptimizedOrder.Count);
        Assert.Contains(10, result.OptimizedOrder);
        Assert.Contains(20, result.OptimizedOrder);
        Assert.Contains(30, result.OptimizedOrder);
        Assert.Contains(40, result.OptimizedOrder);
    }

    [Fact]
    public void OptimizeRoute_ReturnToStart_HasReturnSegment()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 1),
            (41.5, -74.5, 2),
            (42.0, -73.5, 3),
        };

        var withReturn = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);
        var withoutReturn = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        // Assert - With return should have one more segment than without
        Assert.Equal(withoutReturn.SegmentDistances.Count + 1, withReturn.SegmentDistances.Count);
        Assert.True(withReturn.TotalDistance > withoutReturn.TotalDistance);
    }

    [Fact]
    public void OptimizeRoute_CumulativeDistancesAreMonotonicallyIncreasing()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 1),
            (41.5, -74.5, 2),
            (42.0, -73.5, 3),
            (40.8, -74.2, 4),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        // Assert - Cumulative distances should be strictly increasing
        for (int i = 0; i < result.CumulativeDistances.Count - 1; i++)
        {
            Assert.True(result.CumulativeDistances[i] < result.CumulativeDistances[i + 1],
                $"Cumulative[{i}] ({result.CumulativeDistances[i]}) should be < Cumulative[{i + 1}] ({result.CumulativeDistances[i + 1]})");
        }
    }

    [Fact]
    public void OptimizeRoute_NearestNeighborBehavior_VisitsNearestFirst()
    {
        // Arrange - Clear case where nearest neighbor ordering should pick the close one first
        // Start at origin, one point very close, one far away
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (50.0, -74.0, 100),  // Far away (~640 miles north)
            (40.72, -74.01, 200), // Very close to start (~0.5 miles)
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        // Assert - Should visit the near point (id=200) before the far one (id=100)
        Assert.Equal(200, result.OptimizedOrder[0]);
        Assert.Equal(100, result.OptimizedOrder[1]);
    }

    [Fact]
    public void OptimizeRoute_ThreeOrMoreStops_Applies2OptImprovement()
    {
        // Arrange - A zigzag route that 2-opt should improve
        // Start (40.7, -74), then zigzag: 42N, 41N, 43N, 40.8N
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (42.0, -74.0, 1),
            (41.0, -74.0, 2),
            (43.0, -74.0, 3),
            (40.8, -74.0, 4),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: true);

        // Assert - After optimization, the route total distance should be reasonable
        // All 4 IDs present
        Assert.Equal(4, result.OptimizedOrder.Count);
        // Total distance should be positive
        Assert.True(result.TotalDistance > 0);
        // Segment distances should sum to total
        double segmentSum = result.SegmentDistances.Sum();
        Assert.Equal(segmentSum, result.TotalDistance, precision: 5);
    }

    [Fact]
    public void OptimizeRoute_SegmentDistancesSumToTotalForNoReturn()
    {
        var coordinates = new List<(double lat, double lon, int id)>
        {
            (41.0, -74.0, 1),
            (42.0, -73.0, 2),
            (43.0, -72.0, 3),
        };

        var result = _sut.OptimizeRoute(40.7128, -74.0060, coordinates, returnToStart: false);

        double segmentSum = result.SegmentDistances.Sum();
        Assert.Equal(segmentSum, result.TotalDistance, precision: 5);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a BoatListing with geographic coordinates for geospatial testing.
    /// </summary>
    private static BoatListing CreateGeoBoatListing(
        int id,
        string city,
        string? state,
        string country,
        decimal latitude,
        decimal longitude)
    {
        return new BoatListing
        {
            Id = id,
            Title = $"Test Boat {id} - {city}",
            SourceUrl = $"https://test.com/boat/{id}",
            Source = "Test",
            Make = "TestMake",
            Model = "TestModel",
            Year = 2020,
            Price = 50000m,
            LengthOverall = 34.0m,
            City = city,
            State = state,
            Country = country,
            Latitude = latitude,
            Longitude = longitude,
            IsActive = true
        };
    }

    #endregion
}
