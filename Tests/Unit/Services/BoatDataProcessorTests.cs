using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;
using SailNexus.Services.Boats;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// Unit tests for BoatDataProcessor - processes scraped boat data into Boat entities,
/// calculates performance ratios, and merges specification data.
/// </summary>
public class BoatDataProcessorTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly Mock<ILogger<BoatDataProcessor>> _mockLogger;
    private readonly BoatDataProcessor _processor;
    private bool _disposed;

    public BoatDataProcessorTests()
    {
        // Use InMemory database with transaction warning suppressed
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"BoatDataProcessorTest_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new SailboatNexusContext(options);
        _context.Database.EnsureCreated();

        _mockLogger = new Mock<ILogger<BoatDataProcessor>>();
        _processor = new BoatDataProcessor(_context, _mockLogger.Object);
    }

    #region Helpers

    private static BoatDto CreateFullBoatDto(
        string make = "Catalina",
        string model = "34",
        decimal? loa = 34.5m,
        decimal? lwl = 29.17m,
        decimal? beam = 11.75m,
        decimal? draft = 5.58m,
        decimal? displacement = 11950m,
        decimal? ballast = 4400m,
        decimal? sailAreaTotal = 529m)
    {
        return new BoatDto
        {
            Make = make,
            Model = model,
            LengthOverall = loa,
            LengthWaterline = lwl,
            Beam = beam,
            Draft = draft,
            Displacement = displacement,
            Ballast = ballast,
            SailAreaTotal = sailAreaTotal,
            SailAreaReported = sailAreaTotal,
            HullTypeDetailed = "Fin with bulb",
            HullMaterial = "Fiberglass",
            ConstructionMethod = "Hand-laid fiberglass",
            RiggingTypeDetailed = "Fractional Sloop",
            BallastType = "Lead",
            DesignerFull = "Frank Butler",
            BuilderHistory = "Catalina Yachts",
            YearIntroduced = 1986,
            YearDiscontinued = 2004,
            UnitsBuilt = 2100,
            EngineType = "Diesel",
            EngineHP = 25,
            FuelCapacity = 22m,
            WaterCapacity = 50m,
            Berths = 6,
            Heads = 1,
            HistoricalNotes = "One of the most popular sailboats ever made"
        };
    }

    private static BoatDto CreateMinimalBoatDto(string make = "Catalina", string model = "22")
    {
        return new BoatDto
        {
            Make = make,
            Model = model
        };
    }

    private static Boat CreateExistingBoat(
        string make = "Catalina",
        string model = "34",
        decimal? loa = null,
        decimal? lwl = null)
    {
        return new Boat
        {
            Make = make,
            Model = model,
            LengthOverall = loa,
            LengthWaterline = lwl
        };
    }

    #endregion

    // ProcessBoatDataAsync Tests

    #region ProcessBoatDataAsync

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_NullExistingBoat_CreatesNewBoatEntity()
    {
        var specData = CreateFullBoatDto("Beneteau", "Oceanis 41");

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        Assert.NotNull(result);
        Assert.Equal("Beneteau", result.Make);
        Assert.Equal("Oceanis 41", result.Model);

        // Verify it was persisted to the database
        var savedBoat = await _context.Boats.FirstOrDefaultAsync(b => b.Make == "Beneteau" && b.Model == "Oceanis 41");
        Assert.NotNull(savedBoat);
        Assert.Equal(result.Id, savedBoat.Id);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_ExistingBoat_UpdatesExistingEntity()
    {
        var existingBoat = CreateExistingBoat("Hunter", "33");
        _context.Boats.Add(existingBoat);
        await _context.SaveChangesAsync();
        var originalId = existingBoat.Id;

        var specData = CreateFullBoatDto("Hunter", "33", loa: 33.0m, lwl: 28.0m);

        var result = await _processor.ProcessBoatDataAsync(existingBoat, specData);

        Assert.Equal(originalId, result.Id);
        Assert.Equal(33.0m, result.LengthOverall);
        Assert.Equal(28.0m, result.LengthWaterline);

        // Verify only one boat in DB with this make/model
        var count = await _context.Boats.CountAsync(b => b.Make == "Hunter" && b.Model == "33");
        Assert.Equal(1, count);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_MapsSpecificationFields_AllDimensionsMapped()
    {
        var specData = CreateFullBoatDto();

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        // Assert - verify all dimension fields were mapped
        Assert.Equal(34.5m, result.LengthOverall);
        Assert.Equal(29.17m, result.LengthWaterline);
        Assert.Equal(11.75m, result.Beam);
        Assert.Equal(5.58m, result.Draft);
        Assert.Equal(11950m, result.Displacement);
        Assert.Equal(4400m, result.Ballast);
        Assert.Equal("Lead", result.BallastType);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_MapsHullAndRiggingDetails()
    {
        var specData = CreateFullBoatDto();

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        Assert.Equal("Fin with bulb", result.HullTypeDetailed);
        Assert.Equal("Fiberglass", result.HullMaterial);
        Assert.Equal("Hand-laid fiberglass", result.ConstructionMethod);
        Assert.Equal("Fractional Sloop", result.RiggingTypeDetailed);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_MapsDesignerAndProductionInfo()
    {
        var specData = CreateFullBoatDto();

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        Assert.Equal("Frank Butler", result.DesignerFull);
        Assert.Equal("Catalina Yachts", result.BuilderHistory);
        Assert.Equal(1986, result.YearIntroduced);
        Assert.Equal(2004, result.YearDiscontinued);
        Assert.Equal(2100, result.UnitsBuilt);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_MapsEngineAndAccommodations()
    {
        var specData = CreateFullBoatDto();

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        Assert.Equal("Diesel", result.EngineStandard);
        Assert.Equal(25, result.EngineHorsepowerStandard);
        Assert.Equal(22m, result.FuelCapacity);
        Assert.Equal(50m, result.WaterCapacity);
        Assert.Equal(6, result.Berths);
        Assert.Equal(1, result.Heads);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_CalculatesPerformanceRatios()
    {
        var specData = CreateFullBoatDto();

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        // Assert - all performance ratios should be populated given full data
        Assert.NotNull(result.HullSpeed);
        Assert.NotNull(result.DisplacementLengthRatio);
        Assert.NotNull(result.ComfortRatio);
        Assert.NotNull(result.CapsizeScreeningFormula);
        Assert.NotNull(result.SailAreaDisplacementRatio);

        // Hull speed should be approximately 1.34 * sqrt(29.17) = ~7.23 knots
        Assert.InRange(result.HullSpeed!.Value, 7.0m, 7.5m);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatDataAsync_MinimalData_CreatesBoatWithNullOptionalFields()
    {
        var specData = CreateMinimalBoatDto("Pearson", "Triton");

        var result = await _processor.ProcessBoatDataAsync(null, specData);

        Assert.Equal("Pearson", result.Make);
        Assert.Equal("Triton", result.Model);
        Assert.Null(result.LengthOverall);
        Assert.Null(result.Beam);
        Assert.Null(result.Displacement);
        Assert.Null(result.HullSpeed);
        Assert.Null(result.ComfortRatio);
    }

    #endregion

    // CalculatePerformanceRatiosAsync Tests

    #region CalculatePerformanceRatiosAsync

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_AllDimensionsProvided_AllRatiosCalculated()
    {
        // Arrange - a typical 34-footer
        var specData = CreateFullBoatDto();

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.HullSpeed);
        Assert.NotNull(result.DisplacementLengthRatio);
        Assert.NotNull(result.ComfortRatio);
        Assert.NotNull(result.CapsizeScreeningFormula);
        Assert.NotNull(result.SailAreaDisplacementRatio);
        Assert.True(result.AllRequiredDimensionsAvailable);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_HullSpeedFormula_CorrectCalculation()
    {
        // Arrange - LWL of 25 ft: Hull Speed = 1.34 * sqrt(25) = 1.34 * 5 = 6.70
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            LengthWaterline = 25.0m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.HullSpeed);
        var expected = (decimal)(1.34 * Math.Sqrt(25.0));
        Assert.Equal(expected, result.HullSpeed!.Value, precision: 4);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_DisplacementLengthRatio_CorrectFormula()
    {
        // D/L = (Displacement / 2240) / (0.01 * LWL)^3
        // With Displacement=10000, LWL=30:
        // = (10000/2240) / (0.3)^3 = 4.4643 / 0.027 = 165.34
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            Displacement = 10000m,
            LengthWaterline = 30.0m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.DisplacementLengthRatio);
        var expected = (decimal)((10000.0 / 2240.0) / Math.Pow(0.01 * 30.0, 3));
        Assert.Equal(expected, result.DisplacementLengthRatio!.Value, precision: 2);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_SailAreaDisplacementRatio_CorrectFormula()
    {
        // SA/D = SA / (Displacement/64)^0.667
        // With SA=500, Displacement=10000:
        // = 500 / (10000/64)^0.667 = 500 / 156.25^0.667
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            SailAreaTotal = 500m,
            Displacement = 10000m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.SailAreaDisplacementRatio);
        // Production uses 2.0/3.0, not the rounded 0.667 — match exact exponent.
        var expected = (decimal)(500.0 / Math.Pow(10000.0 / 64.0, 2.0 / 3.0));
        Assert.Equal(expected, result.SailAreaDisplacementRatio!.Value, precision: 2);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_CapsizeScreening_CorrectFormula()
    {
        // Capsize Screening = Beam / (Displacement/64)^0.333
        // With Beam=12, Displacement=15000:
        // = 12 / (15000/64)^0.333 = 12 / 234.375^0.333
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            Beam = 12.0m,
            Displacement = 15000m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.CapsizeScreeningFormula);
        var expected = (decimal)(12.0 / Math.Pow(15000.0 / 64.0, 0.333));
        Assert.Equal(expected, result.CapsizeScreeningFormula!.Value, precision: 2);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_MissingLWL_HullSpeedNull()
    {
        // Arrange - no waterline length means hull speed cannot be calculated
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            Displacement = 10000m,
            Beam = 10.0m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.Null(result.HullSpeed);
        Assert.Null(result.DisplacementLengthRatio); // Also needs LWL
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_MissingDisplacement_PartialResults()
    {
        // Arrange - no displacement means several ratios cannot be calculated
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            LengthWaterline = 30.0m,
            Beam = 10.0m,
            SailAreaTotal = 500m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        // Assert - hull speed should still be calculable from LWL alone
        Assert.NotNull(result.HullSpeed);
        // But displacement-dependent ratios should be null
        Assert.Null(result.DisplacementLengthRatio);
        Assert.Null(result.CapsizeScreeningFormula);
        Assert.Null(result.SailAreaDisplacementRatio);
        Assert.Null(result.ComfortRatio);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_ZeroLWL_HullSpeedNull()
    {
        // Arrange - zero LWL should not cause division by zero
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            LengthWaterline = 0m,
            Displacement = 10000m,
            Beam = 10m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.Null(result.HullSpeed);
        Assert.Null(result.DisplacementLengthRatio);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_PreExistingRatiosInDto_UsesProvidedValues()
    {
        // Arrange - DTO already has computed ratios (e.g., from scraping sailboatdata.com)
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            LengthWaterline = 30.0m,
            Displacement = 10000m,
            Beam = 10m,
            SailAreaTotal = 500m,
            HullSpeed = 99.9m, // Pre-scraped value
            ComfortRatio = 42.0m,
            DisplacementLengthRatio = 200.0m,
            SailAreaDisplacementRatio = 18.5m,
            CapsizeScreeningFormula = 1.95m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        // Assert - should use the pre-existing scraped values, not recalculate
        Assert.Equal(99.9m, result.HullSpeed);
        Assert.Equal(42.0m, result.ComfortRatio);
        Assert.Equal(200.0m, result.DisplacementLengthRatio);
        Assert.Equal(18.5m, result.SailAreaDisplacementRatio);
        Assert.Equal(1.95m, result.CapsizeScreeningFormula);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task CalculatePerformanceRatiosAsync_ComfortRatio_CorrectFormula()
    {
        // Comfort = Displacement / (0.65 * (0.7*LWL + 0.3*LOA) * Beam^1.33)
        var specData = new BoatDto
        {
            Make = "Test",
            Model = "Boat",
            LengthOverall = 34.0m,
            LengthWaterline = 29.0m,
            Beam = 11.5m,
            Displacement = 12000m
        };

        var result = await _processor.CalculatePerformanceRatiosAsync(specData);

        Assert.NotNull(result.ComfortRatio);
        var lwl = 29.0;
        var loa = 34.0;
        var beam = 11.5;
        var displacement = 12000.0;
        var denominator = 0.65 * (0.7 * lwl + 0.3 * loa) * Math.Pow(beam, 1.33);
        var expected = (decimal)(displacement / denominator);
        Assert.Equal(expected, result.ComfortRatio!.Value, precision: 4);
    }

    #endregion

    // MergeBoatDataAsync Tests

    #region MergeBoatDataAsync

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_EmptyExistingBoat_AddsNewFieldValues()
    {
        var existingBoat = CreateExistingBoat();
        var newData = CreateFullBoatDto();

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData, overwriteExisting: false);

        Assert.NotNull(result.MergedBoat);
        Assert.Equal(34.5m, result.MergedBoat.LengthOverall);
        Assert.Equal(29.17m, result.MergedBoat.LengthWaterline);
        Assert.Equal(11.75m, result.MergedBoat.Beam);
        Assert.True(result.HasSignificantChanges);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_OverwriteFalse_PreservesExistingStringFields()
    {
        var existingBoat = CreateExistingBoat();
        existingBoat.HullTypeDetailed = "Original Hull Type";
        existingBoat.RiggingTypeDetailed = "Original Rig";

        var newData = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            HullTypeDetailed = "New Hull Type",
            RiggingTypeDetailed = "New Rig"
        };

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData, overwriteExisting: false);

        // Assert - existing string values should be preserved
        Assert.Equal("Original Hull Type", result.MergedBoat.HullTypeDetailed);
        Assert.Equal("Original Rig", result.MergedBoat.RiggingTypeDetailed);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_OverwriteTrue_OverwritesExistingFields()
    {
        var existingBoat = CreateExistingBoat();
        existingBoat.HullTypeDetailed = "Original Hull Type";
        existingBoat.LengthOverall = 30.0m;

        var newData = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            HullTypeDetailed = "Updated Hull Type",
            LengthOverall = 34.5m
        };

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData, overwriteExisting: true);

        // Assert - fields should be overwritten
        Assert.Equal("Updated Hull Type", result.MergedBoat.HullTypeDetailed);
        Assert.Equal(34.5m, result.MergedBoat.LengthOverall);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_ChangeScore_ProportionalToUpdatedFields()
    {
        var existingBoat = CreateExistingBoat();

        var newData = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            HullTypeDetailed = "Fin keel",
            RiggingTypeDetailed = "Masthead Sloop"
        };

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData, overwriteExisting: false);

        // Assert - ChangeScore = updatedFields.Count * 10
        // Both HullTypeDetailed and RiggingTypeDetailed are tracked in UpdatedFields
        Assert.Equal(result.UpdatedFields.Count * 10, result.ChangeScore);
        Assert.True(
            result.ChangeScore > 0,
            $"Merging non-empty new data into a boat with overwrite=false should still update untracked fields and produce a positive ChangeScore, got {result.ChangeScore} (UpdatedFields={result.UpdatedFields.Count})");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_EmptyNewData_NoChanges()
    {
        var existingBoat = CreateExistingBoat();
        existingBoat.LengthOverall = 34.0m;
        existingBoat.Beam = 11.5m;
        existingBoat.HullTypeDetailed = "Existing type";

        var newData = CreateMinimalBoatDto(); // Only Make and Model, no dimension data

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData, overwriteExisting: false);

        // Assert - nothing should change since new data has no values to contribute
        Assert.Equal(34.0m, result.MergedBoat.LengthOverall);
        Assert.Equal(11.5m, result.MergedBoat.Beam);
        Assert.Equal("Existing type", result.MergedBoat.HullTypeDetailed);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task MergeBoatDataAsync_MergedBoat_IsSameObjectAsInput()
    {
        // Arrange - verify the merge mutates the existing boat in place
        var existingBoat = CreateExistingBoat();
        var newData = CreateFullBoatDto();

        var result = await _processor.MergeBoatDataAsync(existingBoat, newData);

        // Assert - the MergedBoat should be the same reference as the input
        Assert.Same(existingBoat, result.MergedBoat);
    }

    #endregion

    // ProcessBoatImagesAsync Tests

    #region ProcessBoatImagesAsync

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatImagesAsync_ValidUrls_ReturnsAllUrls()
    {
        var boat = CreateExistingBoat();
        var urls = new List<string>
        {
            "https://example.com/image1.jpg",
            "http://example.com/image2.jpg",
            "https://cdn.boats.com/image3.png"
        };

        var result = await _processor.ProcessBoatImagesAsync(boat, urls);

        Assert.Equal(3, result.Count);
        Assert.Equal("https://example.com/image1.jpg", result[0]);
        Assert.Equal("http://example.com/image2.jpg", result[1]);
        Assert.Equal("https://cdn.boats.com/image3.png", result[2]);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatImagesAsync_EmptyList_ReturnsEmptyList()
    {
        var boat = CreateExistingBoat();

        var result = await _processor.ProcessBoatImagesAsync(boat, new List<string>());

        Assert.Empty(result);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatImagesAsync_FiltersInvalidUrls()
    {
        var boat = CreateExistingBoat();
        var urls = new List<string>
        {
            "https://example.com/valid.jpg",
            "not-a-url",
            "ftp://example.com/wrong-scheme.jpg",
            "",
            "https://example.com/also-valid.png"
        };

        var result = await _processor.ProcessBoatImagesAsync(boat, urls);

        Assert.Equal(2, result.Count);
        Assert.Equal("https://example.com/valid.jpg", result[0]);
        Assert.Equal("https://example.com/also-valid.png", result[1]);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ProcessBoatImagesAsync_AllInvalidUrls_ReturnsEmptyList()
    {
        var boat = CreateExistingBoat();
        var urls = new List<string>
        {
            "not-a-url",
            "ftp://wrong-scheme.jpg",
            "   "
        };

        var result = await _processor.ProcessBoatImagesAsync(boat, urls);

        Assert.Empty(result);
    }

    #endregion

    // UpdateDataQualityMetricsAsync Tests

    #region UpdateDataQualityMetricsAsync

    [Fact]
    [Trait("Category", "Unit")]
    public async Task UpdateDataQualityMetricsAsync_LogsQualityScore()
    {
        var boat = CreateExistingBoat("Beneteau", "Oceanis 38");
        var validationResult = new BoatDataValidationResult
        {
            IsValid = true,
            QualityScore = 85.5m,
            ErrorCount = 0,
            WarningCount = 2
        };

        await _processor.UpdateDataQualityMetricsAsync(boat, validationResult);

        // Assert - verify it logged the quality score
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Debug,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Data quality score")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    // Dispose

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _context?.Dispose();
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}
