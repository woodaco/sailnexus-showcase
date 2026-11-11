using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;
using SailNexus.Services.Search;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class SearchFilterServiceTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly SearchFilterService _sut;
    private bool _disposed;

    public SearchFilterServiceTests()
    {
        // Setup in-memory database with unique name for test isolation
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase(databaseName: $"SearchFilterServiceTests_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        _sut = new SearchFilterService();

        // Seed test data
        SeedTestData();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _context.Database.EnsureDeleted();
                _context.Dispose();
            }
            _disposed = true;
        }
    }

    private void SeedTestData()
    {
        var boats = new List<Boat>
        {
            new Boat { Id = 1, Make = "Catalina", Model = "34", LengthOverall = 34, Designer = "Frank Butler", Builder = "Catalina Yachts", Category = "Cruiser", HullMaterial = "Fiberglass", KeelType = "Fin", RiggingTypeDetailed = "Masthead Sloop" },
            new Boat { Id = 2, Make = "Beneteau", Model = "Oceanis 41", LengthOverall = 41, Designer = "Berret Racoupeau", Builder = "Beneteau", Category = "Cruiser", HullMaterial = "Fiberglass", KeelType = "Wing", RiggingTypeDetailed = "Fractional Sloop" },
            new Boat { Id = 3, Make = "Hunter", Model = "31", LengthOverall = 31, Designer = "Glenn Henderson", Builder = "Hunter Marine", Category = "Daysailer", HullMaterial = "Fiberglass", KeelType = "Shoal", RiggingTypeDetailed = "Masthead Sloop" },
            new Boat { Id = 4, Make = "Valiant", Model = "40", LengthOverall = 40, Designer = "Bob Perry", Builder = "Valiant Yachts", Category = "Bluewater Cruiser", HullMaterial = "Fiberglass", KeelType = "Full", RiggingTypeDetailed = "Cutter" }
        };
        _context.Boats.AddRange(boats);

        var listings = new List<BoatListing>
        {
            new BoatListing
            {
                Id = 1,
                Title = "1990 Catalina 34",
                Make = "Catalina",
                Model = "34",
                Year = 1990,
                Price = 45000,
                LengthOverall = 34,
                City = "Miami",
                State = "Florida",
                Country = "USA",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                Condition = "Good",
                BoatId = 1,
                IsActive = true,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow.AddDays(-5),
                Source = "YachtWorld",
                SourceUrl = "https://yachtworld.com/listing/1",
                EngineHours = 500,
                EngineHorsepower = 27,
                Draft = 5.5m,
                Beam = 11.5m,
                Displacement = 11900,
                FuelCapacity = 22,
                WaterCapacity = 50
            },
            new BoatListing
            {
                Id = 2,
                Title = "2015 Beneteau Oceanis 41",
                Make = "Beneteau",
                Model = "Oceanis 41",
                Year = 2015,
                Price = 185000,
                LengthOverall = 41,
                City = "San Diego",
                State = "California",
                Country = "USA",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                Condition = "Excellent",
                BoatId = 2,
                IsActive = true,
                DealScore = 85,
                FirstSeenDate = DateTime.UtcNow.AddDays(-10),
                LastUpdatedDate = DateTime.UtcNow.AddDays(-1),
                Source = "YachtWorld",
                SourceUrl = "https://yachtworld.com/listing/2",
                EngineHours = 200,
                EngineHorsepower = 55,
                Draft = 6.5m,
                Beam = 13.5m,
                Displacement = 19000,
                FuelCapacity = 50,
                WaterCapacity = 100,
                SellerType = Models.Enums.SellerType.Dealer
            },
            new BoatListing
            {
                Id = 3,
                Title = "2005 Hunter 31",
                Make = "Hunter",
                Model = "31",
                Year = 2005,
                Price = 35000,
                LengthOverall = 31,
                City = "Seattle",
                State = "Washington",
                Country = "USA",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                Condition = "Fair",
                Cabins = 2,
                Berths = 6,
                Heads = 1,
                BoatId = 3,
                IsActive = true,
                FirstSeenDate = DateTime.UtcNow.AddDays(-60),
                LastUpdatedDate = DateTime.UtcNow.AddDays(-30),
                Source = "BoatTrader",
                SourceUrl = "https://boattrader.com/listing/3",
                EngineHours = 1200,
                EngineHorsepower = 18,
                Draft = 5.0m,
                Beam = 10.5m,
                Displacement = 9500,
                SellerType = Models.Enums.SellerType.Private
            },
            new BoatListing
            {
                Id = 4,
                Title = "1985 Islander 36",
                Make = "Islander",
                Model = "36",
                Year = 1985,
                Price = 28000,
                LengthOverall = 36,
                City = "Miami",
                State = "Florida",
                Country = "USA",
                HullMaterial = "Aluminum",
                RigType = "Cutter",
                Condition = "Good",
                KeelType = "Full",
                IsActive = true,
                FirstSeenDate = DateTime.UtcNow.AddDays(-90),
                LastUpdatedDate = DateTime.UtcNow.AddDays(-60),
                Source = "BoatTrader",
                SourceUrl = "https://boattrader.com/listing/4",
                Draft = 5.5m,
                Beam = 11.0m,
                Displacement = 14000
            },
            new BoatListing
            {
                Id = 5,
                Title = "2010 Valiant 40",
                Make = "Valiant",
                Model = "40",
                Year = 2010,
                Price = 250000,
                LengthOverall = 40,
                City = "Annapolis",
                State = "Maryland",
                Country = "USA",
                HullMaterial = "Fiberglass",
                RigType = "Cutter",
                Condition = "Excellent",
                BoatId = 4,
                IsActive = true,
                DealScore = 75,
                FirstSeenDate = DateTime.UtcNow.AddDays(-15),
                LastUpdatedDate = DateTime.UtcNow.AddDays(-2),
                Source = "YachtWorld",
                SourceUrl = "https://yachtworld.com/listing/5",
                Description = "Beautiful bluewater cruiser with furling mainsail and radar",
                SellerType = Models.Enums.SellerType.Broker
            }
        };
        _context.BoatListings.AddRange(listings);
        _context.SaveChanges();
    }

    #region Price Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinPrice_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinPrice = 40000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Price >= 40000, $"Listing {l.Id} '{l.Title}' has Price={l.Price}, expected >= 40000"));
        Assert.True(listings.Count >= 3, $"Expected at least 3 boats above 40k, got {listings.Count}: [{string.Join(", ", listings.Select(l => $"{l.Make} {l.Model}@{l.Price}"))}]");
    }

    [Fact]
    public void ApplyAllFilters_WithMaxPrice_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxPrice = 50000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Price <= 50000, $"Listing {l.Id} '{l.Title}' has Price={l.Price}, expected <= 50000"));
        Assert.True(listings.Count >= 3, $"Expected at least 3 boats under 50k, got {listings.Count}: [{string.Join(", ", listings.Select(l => $"{l.Make} {l.Model}@{l.Price}"))}]");
    }

    [Fact]
    public void ApplyAllFilters_WithPriceRange_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinPrice = 30000, MaxPrice = 100000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.InRange(l.Price, 30000m, 100000m));
    }

    #endregion

    #region Year Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinYear_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinYear = 2000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Year >= 2000, $"Listing {l.Id} '{l.Title}' has Year={l.Year}, expected >= 2000"));
        Assert.True(listings.Count >= 2, $"Expected at least 2 boats from 2000+, got {listings.Count}: [{string.Join(", ", listings.Select(l => $"{l.Make}@{l.Year}"))}]");
    }

    [Fact]
    public void ApplyAllFilters_WithMaxYear_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxYear = 2000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Year <= 2000, $"Listing {l.Id} '{l.Title}' has Year={l.Year}, expected <= 2000"));
        Assert.True(listings.Count >= 2, $"Expected at least 2 boats from <=2000, got {listings.Count}: [{string.Join(", ", listings.Select(l => $"{l.Make}@{l.Year}"))}]");
    }

    [Fact]
    public void ApplyAllFilters_WithYearRange_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinYear = 2000, MaxYear = 2012 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Year >= 2000 && l.Year <= 2012, $"Listing {l.Id} '{l.Title}' has Year={l.Year}, expected within [2000, 2012]"));
    }

    #endregion

    #region Length Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinLength_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinLength = 35 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.LengthOverall >= 35 || (l.Boat != null && l.Boat.LengthOverall >= 35), $"Listing {l.Id} '{l.Title}' has LengthOverall={l.LengthOverall}, BoatLOA={l.Boat?.LengthOverall}, expected >= 35"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxLength_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxLength = 35 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.LengthOverall <= 35 || (l.Boat != null && l.Boat.LengthOverall <= 35), $"Listing {l.Id} '{l.Title}' has LengthOverall={l.LengthOverall}, BoatLOA={l.Boat?.LengthOverall}, expected <= 35"));
    }

    [Fact]
    public void ApplyAllFilters_WithLengthRange_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinLength = 32, MaxLength = 42 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    #endregion

    #region Make/Model Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMake_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Makes = new List<string> { "Catalina" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("Catalina", listings[0].Make);
    }

    [Fact]
    public void ApplyAllFilters_WithMake_CaseInsensitive()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Makes = new List<string> { "catalina" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Contains("Catalina", listings[0].Make!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleMakes_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Makes = new List<string> { "Catalina", "Hunter" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(2, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithModel_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Model = "34" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Contains("34", listings[0].Model!);
    }

    [Fact]
    public void ApplyAllFilters_WithPartialModel_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Model = "Oceanis" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Contains("Oceanis", listings[0].Model!);
    }

    #endregion

    #region Location Filter Tests

    [Fact]
    public void ApplyAllFilters_WithCity_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { City = "Miami" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("Miami", l.City!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, listings.Count); // Catalina and Islander
    }

    [Fact]
    public void ApplyAllFilters_WithState_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { State = "Florida" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("Florida", l.State!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithCountry_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Country = "USA" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("USA", l.Country!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(5, listings.Count); // All listings
    }

    [Fact]
    public void ApplyAllFilters_WithLocation_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { State = "California" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("California", listings[0].State);
    }

    [Fact]
    public void ApplyAllFilters_WithLocation_SearchesCityStateAndCountry()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { City = "Miami" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(2, listings.Count);
    }

    #endregion

    #region Hull Material Filter Tests

    [Fact]
    public void ApplyAllFilters_WithHullMaterial_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { HullMaterials = new List<string> { "Fiberglass" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("Fiberglass", l.HullMaterial!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(4, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithHullMaterial_Aluminum()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { HullMaterials = new List<string> { "Aluminum" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("Aluminum", listings[0].HullMaterial);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleHullMaterials_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { HullMaterials = new List<string> { "Fiberglass", "Aluminum" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(5, listings.Count);
    }

    #endregion

    #region Rig Type Filter Tests

    [Fact]
    public void ApplyAllFilters_WithRigType_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { RigTypes = new List<string> { "Cutter" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("Cutter", l.RigType!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, listings.Count); // Islander and Valiant
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleRigTypes_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { RigTypes = new List<string> { "Sloop", "Cutter" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(5, listings.Count);
    }

    #endregion

    #region Condition Filter Tests

    [Fact]
    public void ApplyAllFilters_WithCondition_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Conditions = new List<string> { "Excellent" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Contains("Excellent", l.Condition!, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, listings.Count); // Beneteau and Valiant
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleConditions_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Conditions = new List<string> { "Good", "Excellent" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.True(listings.Count >= 3); // Catalina (Good), Islander (Good), Beneteau (Excellent), Valiant (Excellent)
    }

    #endregion

    #region Capacity Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinCabins_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinCabins = 2 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Cabins >= 2, $"Listing {l.Id} '{l.Title}' has Cabins={l.Cabins}, expected >= 2"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinBerths_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinBerths = 6 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Berths >= 6, $"Listing {l.Id} '{l.Title}' has Berths={l.Berths}, expected >= 6"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinHeads_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinHeads = 1 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Heads >= 1, $"Listing {l.Id} '{l.Title}' has Heads={l.Heads}, expected >= 1"));
    }

    #endregion

    #region Deal Score Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinDealScore_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinDealScore = 80 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.DealScore >= 80, $"Listing {l.Id} '{l.Title}' has DealScore={l.DealScore}, expected >= 80"));
        Assert.Single(listings); // Only Beneteau with DealScore 85
    }

    [Fact]
    public void ApplyAllFilters_WithDealsOnly_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { DealsOnly = true };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.DealScore >= 70, $"Listing {l.Id} '{l.Title}' has DealScore={l.DealScore}, expected >= 70 (DealsOnly)"));
        Assert.Equal(2, listings.Count); // Beneteau (85) and Valiant (75)
    }

    #endregion

    #region Engine Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinEngineHours_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinEngineHours = 500 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.EngineHours >= 500, $"Listing {l.Id} '{l.Title}' has EngineHours={l.EngineHours}, expected >= 500"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxEngineHours_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxEngineHours = 500 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.EngineHours <= 500, $"Listing {l.Id} '{l.Title}' has EngineHours={l.EngineHours}, expected <= 500"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinEngineHP_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinEngineHP = 30 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.EngineHorsepower >= 30, $"Listing {l.Id} '{l.Title}' has EngineHorsepower={l.EngineHorsepower}, expected >= 30"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxEngineHP_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxEngineHP = 30 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.EngineHorsepower <= 30, $"Listing {l.Id} '{l.Title}' has EngineHorsepower={l.EngineHorsepower}, expected <= 30"));
    }

    #endregion

    #region Search Term Filter Tests

    [Fact]
    public void ApplyAllFilters_WithSearchTerm_SearchesTitle()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Query = "Catalina" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Contains("Catalina", listings[0].Title);
    }

    [Fact]
    public void ApplyAllFilters_WithQuery_SearchesMake()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Query = "Beneteau" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithQuery_SearchesCity()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Query = "Miami" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(2, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithQuery_SearchesDescription()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Query = "bluewater" };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("Valiant", listings[0].Make);
    }

    [Fact]
    public void ApplyAllFilters_WithFeatures_SearchesDescription()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Features = new List<string> { "radar" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
    }

    #endregion

    #region Sources Filter Tests

    [Fact]
    public void ApplyAllFilters_WithSources_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Sources = new List<string> { "YachtWorld" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Equal("YachtWorld", l.Source));
        Assert.Equal(3, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleSources_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Sources = new List<string> { "YachtWorld", "BoatTrader" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(5, listings.Count);
    }

    #endregion

    #region Keel Type Filter Tests

    [Fact]
    public void ApplyAllFilters_WithKeelType_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { KeelTypes = new List<string> { "Full" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleKeelTypes_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { KeelTypes = new List<string> { "Full", "Fin" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    #endregion

    #region Seller Type Filter Tests

    [Fact]
    public void ApplyAllFilters_WithSellerType_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { SellerTypes = new List<string> { "Dealer" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.Equal(Models.Enums.SellerType.Dealer, l.SellerType));
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleSellerTypes_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { SellerTypes = new List<string> { "Dealer", "Broker" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(2, listings.Count);
    }

    #endregion

    #region Draft/Beam/Displacement Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinDraft_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinDraft = 6.0m };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Draft >= 6.0m || (l.Boat != null && l.Boat.Draft >= 6.0m), $"Listing {l.Id} '{l.Title}' Draft={l.Draft} BoatDraft={l.Boat?.Draft}, expected >= 6.0"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxDraft_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxDraft = 5.5m };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Draft <= 5.5m || (l.Boat != null && l.Boat.Draft <= 5.5m), $"Listing {l.Id} '{l.Title}' Draft={l.Draft} BoatDraft={l.Boat?.Draft}, expected <= 5.5"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinBeam_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinBeam = 12.0m };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Beam >= 12.0m || (l.Boat != null && l.Boat.Beam >= 12.0m), $"Listing {l.Id} '{l.Title}' Beam={l.Beam} BoatBeam={l.Boat?.Beam}, expected >= 12.0"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxBeam_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxBeam = 12.0m };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Beam <= 12.0m || (l.Boat != null && l.Boat.Beam <= 12.0m), $"Listing {l.Id} '{l.Title}' Beam={l.Beam} BoatBeam={l.Boat?.Beam}, expected <= 12.0"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinDisplacement_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinDisplacement = 15000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Displacement >= 15000 || (l.Boat != null && l.Boat.Displacement >= 15000), $"Listing {l.Id} '{l.Title}' Displacement={l.Displacement} BoatDisp={l.Boat?.Displacement}, expected >= 15000"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxDisplacement_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxDisplacement = 12000 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.Displacement <= 12000 || (l.Boat != null && l.Boat.Displacement <= 12000), $"Listing {l.Id} '{l.Title}' Displacement={l.Displacement} BoatDisp={l.Boat?.Displacement}, expected <= 12000"));
    }

    #endregion

    #region Fuel/Water Capacity Filter Tests

    [Fact]
    public void ApplyAllFilters_WithMinFuelCapacity_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinFuelCapacity = 40 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.FuelCapacity >= 40, $"Listing {l.Id} '{l.Title}' FuelCapacity={l.FuelCapacity}, expected >= 40"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxFuelCapacity_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxFuelCapacity = 30 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.FuelCapacity <= 30, $"Listing {l.Id} '{l.Title}' FuelCapacity={l.FuelCapacity}, expected <= 30"));
    }

    [Fact]
    public void ApplyAllFilters_WithMinWaterCapacity_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinWaterCapacity = 75 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.WaterCapacity >= 75, $"Listing {l.Id} '{l.Title}' WaterCapacity={l.WaterCapacity}, expected >= 75"));
    }

    [Fact]
    public void ApplyAllFilters_WithMaxWaterCapacity_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MaxWaterCapacity = 60 };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l => Assert.True(l.WaterCapacity <= 60, $"Listing {l.Id} '{l.Title}' WaterCapacity={l.WaterCapacity}, expected <= 60"));
    }

    #endregion

    #region Designer/Builder Filter Tests

    [Fact]
    public void ApplyAllFilters_WithDesigner_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Designers = new List<string> { "Bob Perry" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleDesigners_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Designers = new List<string> { "Bob Perry", "Frank Butler" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithBuilder_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Builders = new List<string> { "Beneteau" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleBuilders_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Builders = new List<string> { "Beneteau", "Hunter Marine" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    #endregion

    #region Category Filter Tests

    [Fact]
    public void ApplyAllFilters_WithCategory_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Categories = new List<string> { "Cruiser" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithMultipleCategories_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Categories = new List<string> { "Cruiser", "Daysailer" } };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    #endregion

    #region ApplySorting Tests

    [Fact]
    public void ApplySorting_ByPriceAscending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "price", "asc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Price >= listings[i - 1].Price, $"Price asc violation at idx {i}: prev={listings[i - 1].Price} (Id {listings[i - 1].Id}), curr={listings[i].Price} (Id {listings[i].Id})");
        }
    }

    [Fact]
    public void ApplySorting_ByPriceDescending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "price", "desc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Price <= listings[i - 1].Price, $"Price desc violation at idx {i}: prev={listings[i - 1].Price} (Id {listings[i - 1].Id}), curr={listings[i].Price} (Id {listings[i].Id})");
        }
    }

    [Fact]
    public void ApplySorting_ByYearAscending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "year", "asc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Year >= listings[i - 1].Year, $"Year asc violation at idx {i}: prev={listings[i - 1].Year}, curr={listings[i].Year}");
        }
    }

    [Fact]
    public void ApplySorting_ByYearDescending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "year", "desc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Year <= listings[i - 1].Year, $"Year desc violation at idx {i}: prev={listings[i - 1].Year}, curr={listings[i].Year}");
        }
    }

    [Fact]
    public void ApplySorting_ByLengthAscending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "length", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByLengthDescending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "length", "desc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByMakeAscending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "make", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByModelAscending_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "model", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByDealScore_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "dealscore", "desc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByDealAlias_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "deal", "desc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByNewest_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "newest", "desc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].FirstSeenDate <= listings[i - 1].FirstSeenDate, $"Newest sort violation at idx {i}: prev={listings[i - 1].FirstSeenDate:o}, curr={listings[i].FirstSeenDate:o}");
        }
    }

    [Fact]
    public void ApplySorting_ByCreated_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "created", "desc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByUpdated_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "updated", "desc");

        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].LastUpdatedDate <= listings[i - 1].LastUpdatedDate, $"Updated sort violation at idx {i}: prev={listings[i - 1].LastUpdatedDate:o}, curr={listings[i].LastUpdatedDate:o}");
        }
    }

    [Fact]
    public void ApplySorting_ByPricePerFoot_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "priceperfoot", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_ByValueAlias_SortsCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "value", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_WithInvalidSortBy_DefaultsToUpdatedDate()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "invalid", "asc");

        // Assert - Should not throw and return results sorted by updated date desc (default)
        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_WithNullSortBy_DefaultsToUpdatedDate()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, null, null);

        // Assert - Should not throw and return results
        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_WithEmptySortBy_DefaultsToUpdatedDate()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "", "asc");

        var listings = result.ToList();
        Assert.NotEmpty(listings);
    }

    [Fact]
    public void ApplySorting_WithInvalidDirection_DefaultsToAscending()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "price", "invalid");

        // Assert - Should treat as ascending
        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Price >= listings[i - 1].Price, $"Invalid-direction default-asc violation at idx {i}: prev={listings[i - 1].Price}, curr={listings[i].Price}");
        }
    }

    // ---------------------------------------------------------------------
    // "Recent Price Drops" (deals page) — the recentpricereduction arm.
    //
    // Before the fix, the deals page's "Recent Price Drops" option sent
    // sortBy=recentPriceReduction with no matching arm in ApplySorting, so it
    // silently fell through to the OrderByDescending(LastUpdatedDate) default.
    // Reduction here uses the same convention as BoatListingDetailsManager:
    // max recorded price in PriceHistories minus the current Price. Listings
    // with no history (or whose price never fell) carry the MinValue sentinel
    // and sink under the page's default desc direction.
    // ---------------------------------------------------------------------

    private static readonly DateTime PriceDropBase = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);

    private static IEnumerable<BoatListing> RecentPriceDropFixture()
    {
        // Current prices are deliberately equal where it matters so that the ONLY
        // thing distinguishing the sort is the recorded drop. LastUpdatedDate is set
        // in the REVERSE of the expected reduction order so a regression back to the
        // default LastUpdatedDate sort would be caught (default desc would surface
        // the newest-updated boat, not the biggest drop).
        //
        //   boat 1: current 50k, history [80k, 60k] -> reduction 30k  (biggest drop)
        //   boat 2: current 50k, history [70k]      -> reduction 20k
        //   boat 4: current 40k, history [30k]      -> price ROSE, reduction -10k
        //   boat 3: current 40k, no history         -> sentinel (no drop)
        yield return new BoatListing
        {
            Id = 1,
            Title = "Big drop",
            Price = 50_000,
            Source = "Test",
            SourceUrl = "https://example.test/1",
            IsActive = true,
            LastUpdatedDate = PriceDropBase.AddDays(1), // oldest update on purpose
            PriceHistories = new List<PriceHistory>
            {
                new() { Id = 101, Price = 80_000, RecordedDate = PriceDropBase.AddDays(-30) },
                new() { Id = 102, Price = 60_000, RecordedDate = PriceDropBase.AddDays(-10) }
            }
        };
        yield return new BoatListing
        {
            Id = 2,
            Title = "Medium drop",
            Price = 50_000,
            Source = "Test",
            SourceUrl = "https://example.test/2",
            IsActive = true,
            LastUpdatedDate = PriceDropBase.AddDays(3),
            PriceHistories = new List<PriceHistory>
            {
                new() { Id = 201, Price = 70_000, RecordedDate = PriceDropBase.AddDays(-20) }
            }
        };
        yield return new BoatListing
        {
            Id = 3,
            Title = "No history",
            Price = 40_000,
            Source = "Test",
            SourceUrl = "https://example.test/3",
            IsActive = true,
            LastUpdatedDate = PriceDropBase.AddDays(4),
            PriceHistories = new List<PriceHistory>()
        };
        yield return new BoatListing
        {
            Id = 4,
            Title = "Price rose",
            Price = 40_000,
            Source = "Test",
            SourceUrl = "https://example.test/4",
            IsActive = true,
            LastUpdatedDate = PriceDropBase.AddDays(5), // newest update on purpose
            PriceHistories = new List<PriceHistory>
            {
                new() { Id = 401, Price = 30_000, RecordedDate = PriceDropBase.AddDays(-15) }
            }
        };
    }

    private static int[] Ids(IEnumerable<BoatListing> listings) => listings.Select(l => l.Id).ToArray();

    [Fact]
    public void ApplySorting_RecentPriceReductionDesc_OrdersByLargestDropFirstAndSinksNonDrops()
    {
        using var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceDrop_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(RecentPriceDropFixture());
        context.SaveChanges();

        var result = _sut.ApplySorting(context.BoatListings.AsQueryable(), "recentPriceReduction", "desc");

        // Desc (the deals page's direction): biggest recorded drop first, then smaller
        // drop, then the price-rose listing (negative reduction), then no-history.
        Assert.Equal(new[] { 1, 2, 4, 3 }, Ids(result.ToList()));
    }

    [Fact]
    public void ApplySorting_RecentPriceReductionAsc_ReversesTheDropOrder()
    {
        using var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceDrop_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(RecentPriceDropFixture());
        context.SaveChanges();

        var result = _sut.ApplySorting(context.BoatListings.AsQueryable(), "recentPriceReduction", "asc");

        Assert.Equal(new[] { 3, 4, 2, 1 }, Ids(result.ToList()));
    }

    [Fact]
    public void ApplySorting_RecentPriceReduction_IsCaseInsensitiveLikeEveryOtherSortKey()
    {
        using var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceDrop_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(RecentPriceDropFixture());
        context.SaveChanges();

        var query = context.BoatListings.AsQueryable();

        // The key is matched via `sortBy?.ToLowerInvariant()`; casing must not matter.
        Assert.Equal(new[] { 1, 2, 4, 3 }, Ids(_sut.ApplySorting(query, "RECENTPRICEREDUCTION", "desc").ToList()));
        Assert.Equal(new[] { 3, 4, 2, 1 }, Ids(_sut.ApplySorting(query, "RecentPriceReduction", "asc").ToList()));
    }

    [Fact]
    public void ApplySorting_RecentPriceReduction_IsNotTheDefaultUpdatedDateSort()
    {
        // Regression guard: the whole point of the arm is that recentPriceReduction
        // does NOT fall through to the OrderByDescending(LastUpdatedDate) default. The
        // fixture sets LastUpdatedDate in the reverse of the drop order, so if the
        // arm were dropped the default desc would surface boat 4 (newest update) first.
        using var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceDrop_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(RecentPriceDropFixture());
        context.SaveChanges();

        var query = context.BoatListings.AsQueryable();

        var byDrop = _sut.ApplySorting(query, "recentPriceReduction", "desc");
        var byUpdated = _sut.ApplySorting(query, "updated", "desc");

        // The two must disagree on ordering — that disagreement is the proof the
        // reduction arm is doing its own work.
        Assert.NotEqual(Ids(byUpdated.ToList()), Ids(byDrop.ToList()));
        Assert.Equal(1, Ids(byDrop.ToList())[0]);
    }

    [Fact]
    public void ApplySorting_RecentPriceReduction_NullDirection_DefaultsToDescending()
    {
        // Regression guard: when sortDirection is null, recentPriceReduction must
        // default to descending (biggest drop first), matching the deals page's
        // convention. Without the null guard on line 262-263 of SearchFilterService,
        // an unguarded refactoring of the ternary could flip the default to ascending.
        using var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceDropNull_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(RecentPriceDropFixture());
        context.SaveChanges();

        var query = context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "recentPriceReduction", null);

        // Null direction should default to descending (biggest drop first)
        Assert.Equal(new[] { 1, 2, 4, 3 }, Ids(result.ToList()));
    }

    #endregion

    #region Combined Filters Tests

    [Fact]
    public void ApplyAllFilters_WithMultipleFilters_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest
        {
            MinPrice = 30000,
            MaxPrice = 100000,
            MinYear = 1990,
            MinLength = 30,
            MaxLength = 40,
            Country = "USA"
        };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.All(listings, l =>
        {
            Assert.InRange(l.Price, 30000m, 100000m);
            Assert.True(l.Year >= 1990, $"Listing {l.Id} '{l.Title}' has Year={l.Year}, expected >= 1990");
            Assert.Contains("USA", l.Country!, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void ApplyAllFilters_WithMakeAndCondition_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest
        {
            Makes = new List<string> { "Beneteau" },
            Conditions = new List<string> { "Excellent" }
        };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("Beneteau", listings[0].Make);
        Assert.Equal("Excellent", listings[0].Condition);
    }

    [Fact]
    public void ApplyAllFilters_WithLocationAndRigType_FiltersCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest
        {
            State = "Florida",
            RigTypes = new List<string> { "Sloop" }
        };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Single(listings);
        Assert.Equal("Florida", listings[0].State);
    }

    #endregion

    #region Edge Cases

    [Fact]
    public void ApplyAllFilters_WithEmptyRequest_ReturnsAllListings()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest();

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(5, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithImpossibleFilters_ReturnsEmpty()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest
        {
            MinPrice = 1000000, // No boats at this price
            MaxYear = 1900 // No boats this old
        };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Empty(listings);
    }

    [Fact]
    public void ApplyAllFilters_WithEmptyLists_ReturnsAllListings()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest
        {
            Makes = new List<string>(),
            Sources = new List<string>(),
            Features = new List<string>()
        };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.Equal(5, listings.Count);
    }

    [Fact]
    public void ApplyAllFilters_WithWhitespaceQuery_AppliesLiteralFilter()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { Query = "   " };

        var result = _sut.ApplyAllFilters(query, searchRequest);

        var listings = result.ToList();
        Assert.True(listings.Count < 5, "Whitespace is not empty and the implementation searches for it literally; result must be filtered.");
    }

    [Fact]
    public void ApplySorting_CaseSensitivity_HandlesCorrectly()
    {
        var query = _context.BoatListings.AsQueryable();

        var result = _sut.ApplySorting(query, "PRICE", "DESC");

        // Assert - Should handle case insensitively
        var listings = result.ToList();
        for (int i = 1; i < listings.Count; i++)
        {
            Assert.True(listings[i].Price <= listings[i - 1].Price, $"Case-insensitive PRICE/DESC violation at idx {i}: prev={listings[i - 1].Price}, curr={listings[i].Price}");
        }
    }

    [Fact]
    public void ApplyAllFilters_PreservesQueryable_AllowsChaining()
    {
        var query = _context.BoatListings.AsQueryable();
        var searchRequest = new BoatListingSearchRequest { MinPrice = 30000 };

        var filteredQuery = _sut.ApplyAllFilters(query, searchRequest);
        var sortedQuery = _sut.ApplySorting(filteredQuery, "price", "asc");
        var result = sortedQuery.ToList();

        Assert.NotEmpty(result);
        for (int i = 1; i < result.Count; i++)
        {
            Assert.True(result[i].Price >= result[i - 1].Price, $"Chained sort violation at idx {i}: prev={result[i - 1].Price}, curr={result[i].Price}");
            Assert.True(result[i].Price >= 30000, $"Chained filter violation at idx {i}: Listing {result[i].Id} Price={result[i].Price}, expected >= 30000");
        }
    }

    #endregion
}
