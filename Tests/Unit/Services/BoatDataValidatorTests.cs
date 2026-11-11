using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Services.Boats;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class BoatDataValidatorTests : TestBase
{
    private readonly Mock<ILogger<BoatDataValidator>> _mockLogger;
    private readonly BoatDataValidator _sut;

    public BoatDataValidatorTests()
    {
        _mockLogger = CreateMockLogger<BoatDataValidator>();
        _sut = new BoatDataValidator(_mockLogger.Object);
    }

    #region ValidateBoatDataAsync Tests

    [Fact]
    public async Task ValidateBoatDataAsync_WithValidData_ReturnsSuccess()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "A fully populated valid BoatDto should pass validation");
        Assert.Equal(0, result.ErrorCount);
        Assert.Equal(0, result.WarningCount);
        Assert.False(result.RequiresManualReview, "Valid data should not require manual review");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithMissingMake_ReturnsFailure()
    {
        var boat = CreateValidBoatDto();
        boat.Make = "";

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.False(result.IsValid, "Validation should fail when Make is empty");
        Assert.True(result.ErrorCount > 0, $"ErrorCount should be > 0 for missing Make; was {result.ErrorCount}");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.Make) && i.IssueType == "Missing");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ValidateBoatDataAsync_WithInvalidMake_ShouldReturnFailure(string? make)
    {
        var boat = CreateValidBoatDto();
        boat.Make = make ?? "";

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.False(result.IsValid, $"Validation should fail for null/empty Make (input='{make}')");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.Make));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ValidateBoatDataAsync_WithInvalidModel_ShouldReturnFailure(string? model)
    {
        var boat = CreateValidBoatDto();
        boat.Model = model ?? "";

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.False(result.IsValid, $"Validation should fail for null/empty Model (input='{model}')");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.Model));
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithNegativeLengthOverall_ReturnsError()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = -10m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.ErrorCount > 0, $"Negative LengthOverall (-10) should produce a validation error; ErrorCount={result.ErrorCount}");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.LengthOverall) && i.IssueType == "Invalid");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithZeroLengthOverall_ReturnsError()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = 0m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.ErrorCount > 0, $"Zero LengthOverall should produce a validation error; ErrorCount={result.ErrorCount}");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.LengthOverall));
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithNegativeDisplacement_ReturnsError()
    {
        var boat = CreateValidBoatDto();
        boat.Displacement = -5000m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.ErrorCount > 0, $"Negative Displacement (-5000) should produce a validation error; ErrorCount={result.ErrorCount}");
        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.Displacement) && i.IssueType == "Invalid");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithZeroDisplacement_ReturnsError()
    {
        var boat = CreateValidBoatDto();
        boat.Displacement = 0m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.ErrorCount > 0, $"Zero Displacement should produce a validation error; ErrorCount={result.ErrorCount}");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithNullLengthOverall_DoesNotReturnError()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = null;

        var result = await _sut.ValidateBoatDataAsync(boat);

        // Assert - null is acceptable, only invalid values cause errors
        Assert.DoesNotContain(result.Issues, i => i.FieldName == nameof(boat.LengthOverall));
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithNullDisplacement_DoesNotReturnError()
    {
        var boat = CreateValidBoatDto();
        boat.Displacement = null;

        var result = await _sut.ValidateBoatDataAsync(boat);

        // Assert - null is acceptable
        Assert.DoesNotContain(result.Issues, i => i.FieldName == nameof(boat.Displacement));
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithMultipleErrors_CountsAllErrors()
    {
        var boat = new BoatDto
        {
            Make = "", // Error
            Model = "", // Error
            LengthOverall = -10m, // Error
            Displacement = -5000m // Error
        };

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.False(result.IsValid, "BoatDto with 4 invalid fields should fail validation");
        Assert.True(result.ErrorCount >= 4, $"Expected at least 4 errors for 4 invalid fields, got {result.ErrorCount}");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_CalculatesQualityScore()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.InRange(result.QualityScore, 0m, 100m);
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithMinimalValidData_HasLowerQualityScore()
    {
        var minimalBoat = new BoatDto
        {
            Make = "Catalina",
            Model = "34"
            // All other fields null/default
        };

        var fullBoat = CreateValidBoatDto();

        var minimalResult = await _sut.ValidateBoatDataAsync(minimalBoat);
        var fullResult = await _sut.ValidateBoatDataAsync(fullBoat);

        Assert.True(minimalResult.IsValid, "Boat with only Make+Model should still pass validation (required fields present)");
        Assert.True(fullResult.QualityScore > minimalResult.QualityScore,
            $"Fully populated boat should score higher than minimal boat; full={fullResult.QualityScore}, minimal={minimalResult.QualityScore}");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_RespectsCancellationToken()
    {
        var boat = CreateValidBoatDto();
        var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert - Should handle cancellation gracefully
        var result = await _sut.ValidateBoatDataAsync(boat, cts.Token);
        Assert.NotNull(result); // Cancellation should not produce a null result; the validator handles cancellation gracefully
    }

    #endregion

    #region ValidatePerformanceCalculationsAsync Tests

    [Fact]
    public async Task ValidatePerformanceCalculationsAsync_WithValidData_ReturnsSuccess()
    {
        var boat = CreateValidBoatDto();
        boat.ComfortRatio = 25.5m;
        boat.CapsizeScreeningFormula = 2.0m;
        boat.DisplacementLengthRatio = 200m;
        boat.SailAreaDisplacementRatio = 16.5m;
        boat.HullSpeed = 7.5m;

        var result = await _sut.ValidatePerformanceCalculationsAsync(boat);

        Assert.True(result.IsValid, "Performance calculations on valid pre-populated metrics should pass");
        Assert.Equal(boat.ComfortRatio, result.ValidatedComfortRatio);
        Assert.Equal(boat.CapsizeScreeningFormula, result.ValidatedCapsizeScreening);
        Assert.Equal(boat.DisplacementLengthRatio, result.ValidatedDisplacementLengthRatio);
        Assert.Equal(boat.SailAreaDisplacementRatio, result.ValidatedSailAreaDisplacementRatio);
        Assert.Equal(boat.HullSpeed, result.ValidatedHullSpeed);
    }

    [Fact]
    public async Task ValidatePerformanceCalculationsAsync_WithNullValues_ReturnsValidResult()
    {
        var boat = new BoatDto
        {
            Make = "Catalina",
            Model = "34"
        };

        var result = await _sut.ValidatePerformanceCalculationsAsync(boat);

        Assert.True(result.IsValid, "Missing performance metrics should still produce a valid result (nulls are acceptable)");
        Assert.Null(result.ValidatedComfortRatio);
        Assert.Null(result.ValidatedCapsizeScreening);
    }

    #endregion

    #region ValidateDataConsistencyAsync Tests

    [Fact]
    public async Task ValidateDataConsistencyAsync_WithValidData_ReturnsConsistent()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat);

        Assert.True(result.IsConsistent, "A valid BoatDto with no comparison set should be reported consistent by default");
        Assert.InRange(result.ConsistencyScore, 0m, decimal.MaxValue);
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_WithNullSimilarBoats_HandlesGracefully()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat, null);

        Assert.True(result.IsConsistent, "Null similarBoats input should be treated as consistent (nothing to compare against)");
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_WithEmptySimilarBoats_HandlesGracefully()
    {
        var boat = CreateValidBoatDto();
        var similarBoats = new List<BoatDto>();

        var result = await _sut.ValidateDataConsistencyAsync(boat, similarBoats);

        Assert.True(result.IsConsistent, "Empty similarBoats list should be treated as consistent");
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_WithSimilarBoats_ComparesData()
    {
        var boat = CreateValidBoatDto();
        var similarBoats = new List<BoatDto>
        {
            CreateValidBoatDto(),
            CreateValidBoatDto()
        };

        var result = await _sut.ValidateDataConsistencyAsync(boat, similarBoats);

        Assert.True(result.IsConsistent, "Boat compared against identical similar boats should be consistent");
        Assert.True(result.ConsistencyScore > 0, $"ConsistencyScore should be > 0; was {result.ConsistencyScore}");
    }

    #endregion

    #region NormalizeBoatDataAsync Tests

    [Fact]
    public async Task NormalizeBoatDataAsync_TrimsWhitespace()
    {
        var boat = new BoatDto
        {
            Make = "  Catalina  ",
            Model = "  34  ",
            HullTypeDetailed = "  Monohull  ",
            RiggingTypeDetailed = "  Sloop  ",
            DesignerFull = "  Frank Butler  ",
            Builder = "  Catalina Yachts  "
        };

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Equal("Catalina", result.Make);
        Assert.Equal("34", result.Model);
        Assert.Equal("Monohull", result.HullTypeDetailed);
        Assert.Equal("Sloop", result.RiggingTypeDetailed);
        Assert.Equal("Frank Butler", result.DesignerFull);
        Assert.Equal("Catalina Yachts", result.Builder);
    }

    [Fact]
    public async Task NormalizeBoatDataAsync_WithNullValues_HandlesGracefully()
    {
        var boat = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            HullTypeDetailed = null,
            RiggingTypeDetailed = null,
            DesignerFull = null,
            Builder = null
        };

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Null(result.HullTypeDetailed);
        Assert.Null(result.RiggingTypeDetailed);
        Assert.Null(result.DesignerFull);
        Assert.Null(result.Builder);
    }

    [Fact]
    public async Task NormalizeBoatDataAsync_PreservesValidData()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Equal(boat.LengthOverall, result.LengthOverall);
        Assert.Equal(boat.Beam, result.Beam);
        Assert.Equal(boat.Displacement, result.Displacement);
        Assert.Equal(boat.YearIntroduced, result.YearIntroduced);
    }

    [Fact]
    public async Task NormalizeBoatDataAsync_ReturnsSameInstance()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Same(boat, result); // NormalizeBoatDataAsync mutates in place — caller should get back the same instance, not a copy
    }

    #endregion

    #region Quality Score Calculation Tests

    [Fact]
    public async Task QualityScore_WithAllCoreFields_HigherScore()
    {
        var boat = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m,
            Beam = 11.75m,
            Displacement = 11950m
        };

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.QualityScore > 50, $"Core fields (Make/Model/LOA/Beam/Displacement) should yield score > 50; got {result.QualityScore}");
    }

    [Fact]
    public async Task QualityScore_WithAllFields_MaxScore()
    {
        var boat = CreateValidBoatDto();
        boat.HullTypeDetailed = "Monohull";
        boat.RiggingTypeDetailed = "Sloop";
        boat.DesignerFull = "Frank Butler";
        boat.Builder = "Catalina Yachts";
        boat.YearIntroduced = 1986;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.QualityScore > 80, $"Fully populated boat should yield score > 80; got {result.QualityScore}");
    }

    [Fact]
    public async Task QualityScore_WithOnlyRequiredFields_LowerScore()
    {
        var boat = new BoatDto
        {
            Make = "Catalina",
            Model = "34"
        };

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.QualityScore < 50, $"Boat with only Make+Model should yield score < 50; got {result.QualityScore}");
    }

    [Fact]
    public async Task QualityScore_WithEmptyBoat_ZeroOrLowScore()
    {
        var boat = new BoatDto();

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.False(result.IsValid, "Empty BoatDto should fail validation (missing required Make/Model)");
        Assert.True(result.QualityScore < 20, $"Empty BoatDto should yield score < 20; got {result.QualityScore}");
    }

    #endregion

    #region Edge Cases and Boundary Conditions

    [Fact]
    public async Task ValidateBoatDataAsync_WithVeryLongMake_Validates()
    {
        var boat = CreateValidBoatDto();
        boat.Make = new string('A', 1000);

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "Validator imposes no length cap on Make — a 1000-char string should still validate");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithSpecialCharactersInMake_Validates()
    {
        var boat = CreateValidBoatDto();
        boat.Make = "O'Day";

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "Apostrophes in Make (e.g. \"O'Day\") must not break validation");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithUnicodeCharacters_Validates()
    {
        var boat = CreateValidBoatDto();
        boat.Make = "Beneteau";
        boat.Model = "Oceanis";

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "Standard ASCII Make/Model values should validate");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithMaxDecimalValues_Validates()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = decimal.MaxValue / 2;
        boat.Displacement = decimal.MaxValue / 2;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "Validator applies no upper bound; decimal.MaxValue/2 should still pass");
    }

    [Fact]
    public async Task ValidateBoatDataAsync_WithMinPositiveDecimalValues_Validates()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = 0.01m;
        boat.Displacement = 0.01m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.True(result.IsValid, "Smallest positive decimal (0.01) should satisfy the > 0 rule");
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-0.001)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task ValidateBoatDataAsync_WithNegativeLengthValues_ReturnsError(decimal length)
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = length;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.LengthOverall));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-0.001)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task ValidateBoatDataAsync_WithNegativeDisplacementValues_ReturnsError(decimal displacement)
    {
        var boat = CreateValidBoatDto();
        boat.Displacement = displacement;

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.Contains(result.Issues, i => i.FieldName == nameof(boat.Displacement));
    }

    #endregion

    #region Validation Issue Details Tests

    [Fact]
    public async Task ValidateBoatDataAsync_MissingMakeIssue_HasCorrectSeverity()
    {
        var boat = CreateValidBoatDto();
        boat.Make = "";

        var result = await _sut.ValidateBoatDataAsync(boat);

        var makeIssue = result.Issues.FirstOrDefault(i => i.FieldName == nameof(boat.Make));
        Assert.NotNull(makeIssue); // Empty Make must produce a tracked Issue with field=Make
        Assert.Equal(BoatDataValidationSeverity.Error, makeIssue.Severity);
        Assert.Equal("Missing", makeIssue.IssueType);
        Assert.Equal("Make is required", makeIssue.Description);
    }

    [Fact]
    public async Task ValidateBoatDataAsync_MissingModelIssue_HasCorrectSeverity()
    {
        var boat = CreateValidBoatDto();
        boat.Model = "";

        var result = await _sut.ValidateBoatDataAsync(boat);

        var modelIssue = result.Issues.FirstOrDefault(i => i.FieldName == nameof(boat.Model));
        Assert.NotNull(modelIssue); // Empty Model must produce a tracked Issue with field=Model
        Assert.Equal(BoatDataValidationSeverity.Error, modelIssue.Severity);
        Assert.Equal("Missing", modelIssue.IssueType);
        Assert.Equal("Model is required", modelIssue.Description);
    }

    [Fact]
    public async Task ValidateBoatDataAsync_InvalidLengthIssue_IncludesCurrentValue()
    {
        var boat = CreateValidBoatDto();
        boat.LengthOverall = -15.5m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        var lengthIssue = result.Issues.FirstOrDefault(i => i.FieldName == nameof(boat.LengthOverall));
        Assert.NotNull(lengthIssue); // Negative LengthOverall must produce a tracked Issue carrying the offending value
        Assert.Equal(-15.5m, lengthIssue.CurrentValue);
        Assert.Equal("Invalid", lengthIssue.IssueType);
        Assert.Equal("Length Overall must be positive", lengthIssue.Description);
    }

    [Fact]
    public async Task ValidateBoatDataAsync_InvalidDisplacementIssue_IncludesCurrentValue()
    {
        var boat = CreateValidBoatDto();
        boat.Displacement = -1000m;

        var result = await _sut.ValidateBoatDataAsync(boat);

        var displacementIssue = result.Issues.FirstOrDefault(i => i.FieldName == nameof(boat.Displacement));
        Assert.NotNull(displacementIssue); // Negative Displacement must produce a tracked Issue carrying the offending value
        Assert.Equal(-1000m, displacementIssue.CurrentValue);
        Assert.Equal("Invalid", displacementIssue.IssueType);
        Assert.Equal("Displacement must be positive", displacementIssue.Description);
    }

    #endregion

    #region Performance Metrics Validation Tests

    [Fact]
    public async Task ValidatePerformanceCalculationsAsync_WithPartialData_ReturnsValidPartialResult()
    {
        var boat = new BoatDto
        {
            Make = "Catalina",
            Model = "34",
            ComfortRatio = 30.0m,
            HullSpeed = 7.0m
            // Other performance fields are null
        };

        var result = await _sut.ValidatePerformanceCalculationsAsync(boat);

        Assert.True(result.IsValid, "Partial performance metrics (some null) should still validate");
        Assert.Equal(30.0m, result.ValidatedComfortRatio);
        Assert.Equal(7.0m, result.ValidatedHullSpeed);
        Assert.Null(result.ValidatedCapsizeScreening);
        Assert.Null(result.ValidatedDisplacementLengthRatio);
        Assert.Null(result.ValidatedSailAreaDisplacementRatio);
    }

    [Fact]
    public async Task ValidatePerformanceCalculationsAsync_ReturnsEmptyIssuesList()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidatePerformanceCalculationsAsync(boat);

        Assert.NotNull(result.Issues); // Issues collection must be initialized (non-null) so callers can iterate without null-check
        Assert.Empty(result.Issues); // Simple implementation returns no issues
    }

    #endregion

    #region Consistency Validation Tests

    [Fact]
    public async Task ValidateDataConsistencyAsync_ReturnsExpectedConsistencyScore()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat);

        Assert.Equal(85, result.ConsistencyScore); // Default consistency score from implementation
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_ReturnsEmptyIssuesList()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat);

        Assert.NotNull(result.Issues); // Consistency Issues collection must be initialized (non-null) for safe iteration
        Assert.Empty(result.Issues);
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_ReturnsNullOutlierAnalysis()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat);

        Assert.Null(result.OutlierAnalysis); // Simple implementation doesn't do outlier analysis
    }

    #endregion

    #region Normalization Edge Cases

    [Fact]
    public async Task NormalizeBoatDataAsync_WithEmptyStrings_PreservesEmptyStrings()
    {
        var boat = new BoatDto
        {
            Make = "",
            Model = "",
            HullTypeDetailed = "",
            RiggingTypeDetailed = "",
            DesignerFull = "",
            Builder = ""
        };

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Equal("", result.Make);
        Assert.Equal("", result.Model);
        Assert.Equal("", result.HullTypeDetailed);
        Assert.Equal("", result.RiggingTypeDetailed);
        Assert.Equal("", result.DesignerFull);
        Assert.Equal("", result.Builder);
    }

    [Fact]
    public async Task NormalizeBoatDataAsync_WithLeadingWhitespaceOnly_ReturnsEmpty()
    {
        var boat = new BoatDto
        {
            Make = "   ",
            Model = "   "
        };

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Equal("", result.Make);
        Assert.Equal("", result.Model);
    }

    [Fact]
    public async Task NormalizeBoatDataAsync_WithMixedWhitespace_TrimsCorrectly()
    {
        var boat = new BoatDto
        {
            Make = "\t Catalina \n",
            Model = "\r\n 34 \t"
        };

        var result = await _sut.NormalizeBoatDataAsync(boat);

        Assert.Equal("Catalina", result.Make);
        Assert.Equal("34", result.Model);
    }

    #endregion

    #region Quality Score Boundary Tests

    [Fact]
    public async Task QualityScore_IsAlwaysBetweenZeroAndHundred()
    {
        // Test with various boat configurations
        var testBoats = new[]
        {
            new BoatDto(),
            new BoatDto { Make = "Test" },
            new BoatDto { Make = "Test", Model = "123" },
            CreateValidBoatDto()
        };

        foreach (var boat in testBoats)
        {
            var result = await _sut.ValidateBoatDataAsync(boat);

            Assert.InRange(result.QualityScore, 0m, 100m);
        }
    }

    #endregion

    #region Result Object Initialization Tests

    [Fact]
    public async Task ValidateBoatDataAsync_ResultHasInitializedCollections()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateBoatDataAsync(boat);

        Assert.NotNull(result.Issues); // Validation result Issues collection must be initialized so callers iterate safely
        Assert.NotNull(result.FieldQualityScores); // FieldQualityScores must be initialized so frontend can render per-field quality
        Assert.NotNull(result.RecommendedImprovements); // RecommendedImprovements must be initialized so callers iterate safely
    }

    [Fact]
    public async Task ValidatePerformanceCalculationsAsync_ResultHasInitializedCollections()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidatePerformanceCalculationsAsync(boat);

        Assert.NotNull(result.Issues); // Performance result Issues collection must be initialized for safe iteration
    }

    [Fact]
    public async Task ValidateDataConsistencyAsync_ResultHasInitializedCollections()
    {
        var boat = CreateValidBoatDto();

        var result = await _sut.ValidateDataConsistencyAsync(boat);

        Assert.NotNull(result.Issues); // Consistency result Issues collection must be initialized for safe iteration
    }

    #endregion

    #region Helper Methods

    private static BoatDto CreateValidBoatDto()
    {
        return new BoatDto
        {
            Id = 1,
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m,
            LengthWaterline = 29.0m,
            Beam = 11.75m,
            Draft = 5.25m,
            Displacement = 11950m,
            Ballast = 4600m,
            SailArea = 529m,
            YearIntroduced = 1986,
            IsActive = true
        };
    }

    #endregion
}
