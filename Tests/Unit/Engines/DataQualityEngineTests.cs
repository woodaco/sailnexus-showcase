using Moq;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for DataQualityEngine - pure business logic engine for data quality assessment.
/// No I/O dependencies; constructor takes only ILogger.
/// </summary>
public class DataQualityEngineTests : TestBase
{
    private readonly DataQualityEngine _sut;
    private readonly Mock<ILogger<DataQualityEngine>> _mockLogger;

    public DataQualityEngineTests()
    {
        _mockLogger = CreateMockLogger<DataQualityEngine>();
        _sut = new DataQualityEngine(_mockLogger.Object);
    }

    #region CalculateDuplicateListings Tests

    [Fact]
    public void CalculateDuplicateListings_WithDuplicates_ReturnsCorrectCount()
    {
        // Arrange - Two pairs of duplicates (same Title, Price, Make, Model)
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, title: "Catalina 34 Sailboat", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 2, title: "Catalina 34 Sailboat", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 3, title: "Beneteau Oceanis 41", price: 120000, make: "Beneteau", model: "Oceanis 41"),
            CreateTestBoatListing(id: 4, title: "Beneteau Oceanis 41", price: 120000, make: "Beneteau", model: "Oceanis 41"),
            CreateTestBoatListing(id: 5, title: "Unique Boat", price: 75000, make: "Hunter", model: "36"),
        };

        var result = _sut.CalculateDuplicateListings(listings);

        // Assert - 2 duplicate groups, each with 1 extra = 2 total duplicates
        Assert.Equal(2, result);
    }

    [Fact]
    public void CalculateDuplicateListings_NoDuplicates_ReturnsZero()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 2, title: "Beneteau 41", price: 120000, make: "Beneteau", model: "Oceanis 41"),
            CreateTestBoatListing(id: 3, title: "Hunter 36", price: 75000, make: "Hunter", model: "36"),
        };

        var result = _sut.CalculateDuplicateListings(listings);

        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateDuplicateListings_EmptyList_ReturnsZero()
    {
        var listings = new List<BoatListing>();

        var result = _sut.CalculateDuplicateListings(listings);

        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateDuplicateListings_TriplicateListing_ReturnsTwoDuplicates()
    {
        // Arrange - Three identical listings = 2 duplicates (3 - 1)
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 2, title: "Catalina 34", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 3, title: "Catalina 34", price: 50000, make: "Catalina", model: "34"),
        };

        var result = _sut.CalculateDuplicateListings(listings);

        Assert.Equal(2, result);
    }

    [Fact]
    public void CalculateDuplicateListings_SameTitleDifferentPrice_NotDuplicate()
    {
        // Arrange - Same title but different prices are NOT duplicates
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34"),
            CreateTestBoatListing(id: 2, title: "Catalina 34", price: 55000, make: "Catalina", model: "34"),
        };

        var result = _sut.CalculateDuplicateListings(listings);

        Assert.Equal(0, result);
    }

    #endregion

    #region CalculateMissingPriceCount Tests

    [Fact]
    public void CalculateMissingPriceCount_ZeroPrice_CountsAsMissing()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, price: 0),
            CreateTestBoatListing(id: 2, price: 50000),
            CreateTestBoatListing(id: 3, price: 0),
        };

        var result = _sut.CalculateMissingPriceCount(listings);

        Assert.Equal(2, result);
    }

    [Fact]
    public void CalculateMissingPriceCount_NegativePrice_CountsAsMissing()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, price: -100),
            CreateTestBoatListing(id: 2, price: 50000),
        };

        var result = _sut.CalculateMissingPriceCount(listings);

        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateMissingPriceCount_AllValid_ReturnsZero()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, price: 50000),
            CreateTestBoatListing(id: 2, price: 100000),
        };

        var result = _sut.CalculateMissingPriceCount(listings);

        Assert.Equal(0, result);
    }

    #endregion

    #region CalculateMissingLocationCount Tests

    [Fact]
    public void CalculateMissingLocationCount_NoCityOrState_CountsAsMissing()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, city: null, state: null),
            CreateTestBoatListing(id: 2, city: "San Diego", state: "CA"),
        };

        var result = _sut.CalculateMissingLocationCount(listings);

        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateMissingLocationCount_EmptyStrings_CountsAsMissing()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, city: "", state: ""),
            CreateTestBoatListing(id: 2, city: "  ", state: "  "),
        };

        var result = _sut.CalculateMissingLocationCount(listings);

        Assert.Equal(2, result);
    }

    [Fact]
    public void CalculateMissingLocationCount_CityOnlyOrStateOnly_NotMissing()
    {
        // Arrange - Having at least city OR state means not missing
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, city: "San Diego", state: null),
            CreateTestBoatListing(id: 2, city: null, state: "CA"),
        };

        var result = _sut.CalculateMissingLocationCount(listings);

        Assert.Equal(0, result);
    }

    #endregion

    #region CalculateMissingImagesCount Tests

    [Fact]
    public void CalculateMissingImagesCount_EmptyCollection_CountsAsMissing()
    {
        var listing1 = CreateTestBoatListing(id: 1);
        listing1.Images = new List<ListingImage>(); // empty

        var listing2 = CreateCompleteBoatListing(id: 2); // has images

        var listings = new List<BoatListing> { listing1, listing2 };

        var result = _sut.CalculateMissingImagesCount(listings);

        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateMissingImagesCount_NullImages_CountsAsMissing()
    {
        var listing = CreateTestBoatListing(id: 1);
        // Images is initialized by default to empty list in BoatListing

        var listings = new List<BoatListing> { listing };

        var result = _sut.CalculateMissingImagesCount(listings);

        // Assert - Default empty ICollection counts as missing
        Assert.Equal(1, result);
    }

    #endregion

    #region CalculateMissingDescriptionCount Tests

    [Fact]
    public void CalculateMissingDescriptionCount_NullDescription_CountsAsMissing()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.Description = null;

        var listings = new List<BoatListing> { listing };

        var result = _sut.CalculateMissingDescriptionCount(listings);

        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateMissingDescriptionCount_WhitespaceDescription_CountsAsMissing()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.Description = "   ";

        var listings = new List<BoatListing> { listing };

        var result = _sut.CalculateMissingDescriptionCount(listings);

        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateMissingDescriptionCount_ValidDescription_NotMissing()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.Description = "Beautiful sailboat in excellent condition.";

        var listings = new List<BoatListing> { listing };

        var result = _sut.CalculateMissingDescriptionCount(listings);

        Assert.Equal(0, result);
    }

    #endregion

    #region CalculateDetailedQualityScore Tests

    [Fact]
    public void CalculateDetailedQualityScore_CompleteBoat_ReturnsHighScore()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        Assert.True(result.OverallScore >= 70, $"Complete boat should score >= 70, got {result.OverallScore}");
        Assert.Equal("A", result.QualityGrade, ignoreCase: true);
    }

    [Fact]
    public void CalculateDetailedQualityScore_MinimalBoat_ReturnsLowScore()
    {
        // Arrange - Boat with only required fields, no optional data
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Some Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0, // Missing price
            LengthOverall = null, // Missing length
            Year = null, // Missing year
            Make = null, // Missing make
            Model = null, // Missing model
            Description = null, // Missing description
            City = null,
            State = null,
            FirstSeenDate = DateTime.UtcNow.AddDays(-200), // Old listing
        };

        var result = _sut.CalculateDetailedQualityScore(listing);

        Assert.True(result.OverallScore < 50, $"Minimal boat should score < 50, got {result.OverallScore}");
    }

    [Fact]
    public void CalculateDetailedQualityScore_ReturnsDimensionScoresDictionary()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        Assert.NotNull(result.DimensionScores);
        Assert.Contains("Completeness", result.DimensionScores.Keys);
        Assert.Contains("Accuracy", result.DimensionScores.Keys);
        Assert.Contains("Consistency", result.DimensionScores.Keys);
        Assert.Contains("Timeliness", result.DimensionScores.Keys);
        Assert.Contains("Reliability", result.DimensionScores.Keys);
    }

    [Fact]
    public void CalculateDetailedQualityScore_OverallIsWeightedAverage()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Overall = 0.30*Completeness + 0.25*Accuracy + 0.15*Consistency + 0.15*Timeliness + 0.15*Reliability
        var expected =
            (result.CompletenessScore * 0.30) +
            (result.AccuracyScore * 0.25) +
            (result.ConsistencyScore * 0.15) +
            (result.TimelinessScore * 0.15) +
            (result.ReliabilityScore * 0.15);

        Assert.Equal(expected, result.OverallScore, precision: 2);
    }

    #endregion

    #region CompletenessScore Tests

    [Fact]
    public void CompletenessScore_NullLocation_FieldNotComplete()
    {
        // Arrange - Listing with no city and no state
        var listing = CreateTestBoatListing(id: 1, city: null, state: null);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Completeness should be less than a listing with location
        var listingWithLocation = CreateTestBoatListing(id: 2, city: "San Diego", state: "CA");
        var resultWithLocation = _sut.CalculateDetailedQualityScore(listingWithLocation);

        Assert.True(result.CompletenessScore < resultWithLocation.CompletenessScore,
            $"Listing without location ({result.CompletenessScore}) should have lower completeness than one with location ({resultWithLocation.CompletenessScore})");
    }

    [Fact]
    public void CompletenessScore_EmptyImages_FieldNotComplete()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.Images = new List<ListingImage>(); // empty

        var result = _sut.CalculateDetailedQualityScore(listing);

        var listingWithImages = CreateCompleteBoatListing(id: 2);
        var resultWithImages = _sut.CalculateDetailedQualityScore(listingWithImages);

        Assert.True(result.CompletenessScore < resultWithImages.CompletenessScore,
            $"Listing without images ({result.CompletenessScore}) should have lower completeness than one with images ({resultWithImages.CompletenessScore})");
    }

    [Fact]
    public void CompletenessScore_AllFieldsPresent_Returns100()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        Assert.Equal(100.0, result.CompletenessScore, precision: 1);
    }

    #endregion

    #region AccuracyScore Tests

    [Fact]
    public void AccuracyScore_ValidPriceAndYear_Returns100()
    {
        // Arrange - Price between 1000 and 50M, year in valid range
        var listing = CreateTestBoatListing(id: 1, price: 50000, year: 2020);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Both price and year are valid, average = 100
        Assert.Equal(100.0, result.AccuracyScore, precision: 1);
    }

    [Fact]
    public void AccuracyScore_NoPriceOrYear_ReturnsNeutral50()
    {
        // Arrange - No price and no year means no accuracy factors, returns default 50
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Test Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0, // Not valid (<=0)
            Year = null, // Absent
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - No accuracy factors available, returns 50
        Assert.Equal(50.0, result.AccuracyScore, precision: 1);
    }

    [Fact]
    public void AccuracyScore_OutOfRangePrice_Returns50()
    {
        // Arrange - Price of 500 is <= 1000, so accuracy = 50 for that factor
        var listing = CreateTestBoatListing(id: 1, price: 500, year: null);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Price accuracy = 50, no year factor, average = 50
        Assert.Equal(50.0, result.AccuracyScore, precision: 1);
    }

    [Fact]
    public void AccuracyScore_InvalidYear_Returns0ForYearFactor()
    {
        // Arrange - Year 1700 is before 1800, so yearAccuracy = 0
        var listing = CreateTestBoatListing(id: 1, price: 50000, year: 1700);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Price accuracy = 100, year accuracy = 0, average = 50
        Assert.Equal(50.0, result.AccuracyScore, precision: 1);
    }

    #endregion

    #region ConsistencyScore Tests

    [Fact]
    public void ConsistencyScore_TitleContainsMake_ReturnsHighScore()
    {
        // Arrange - Title includes the make
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", make: "Catalina");

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Title contains Make, consistency = 100
        Assert.Equal(100.0, result.ConsistencyScore, precision: 1);
    }

    [Fact]
    public void ConsistencyScore_TitleDoesNotContainMake_Returns50()
    {
        // Arrange - Title does NOT include the make
        var listing = CreateTestBoatListing(id: 1, title: "Beautiful Sailboat For Sale", make: "Catalina");

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Title doesn't contain Make, consistency = 50
        Assert.Equal(50.0, result.ConsistencyScore, precision: 1);
    }

    [Fact]
    public void ConsistencyScore_NoData_ReturnsNeutral50()
    {
        // Arrange - No title or no make means no consistency factors
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Test Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            Make = null, // No make
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - No consistency factors, returns 50
        Assert.Equal(50.0, result.ConsistencyScore, precision: 1);
    }

    #endregion

    #region TimelinessScore Tests

    [Fact]
    public void TimelinessScore_RecentListing_ReturnsHighScore()
    {
        // Arrange - Listing created today
        var listing = CreateTestBoatListing(id: 1);
        listing.FirstSeenDate = DateTime.UtcNow;

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Days since created ~0, score = 100 - (0 * 0.5) = ~100
        Assert.True(result.TimelinessScore >= 99.0,
            $"Very recent listing should have timeliness >= 99, got {result.TimelinessScore}");
    }

    [Fact]
    public void TimelinessScore_OldListing_ReturnsLowScore()
    {
        // Arrange - Listing last updated 300 days ago
        // CalculateTimelinessScore uses UpdatedAt (mapped to LastUpdatedDate)
        var listing = CreateTestBoatListing(id: 1);
        listing.FirstSeenDate = DateTime.UtcNow.AddDays(-300);
        listing.LastUpdatedDate = DateTime.UtcNow.AddDays(-300);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Score = max(0, 100 - (300 * 0.1)) = max(0, 70) = 70
        Assert.Equal(70.0, result.TimelinessScore, precision: 1);
    }

    [Fact]
    public void TimelinessScore_100DaysOld_Returns90()
    {
        // Arrange - Listing last updated 100 days ago
        // CalculateTimelinessScore uses UpdatedAt (mapped to LastUpdatedDate)
        var listing = CreateTestBoatListing(id: 1);
        listing.FirstSeenDate = DateTime.UtcNow.AddDays(-100);
        listing.LastUpdatedDate = DateTime.UtcNow.AddDays(-100);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Score = max(0, 100 - (100 * 0.1)) = 90
        Assert.Equal(90.0, result.TimelinessScore, precision: 1);
    }

    #endregion

    #region ReliabilityScore Tests

    [Fact]
    public void ReliabilityScore_HasContactAndImages_ReturnsHighScore()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Contact = 100, Images = 100, average = 100
        Assert.Equal(100.0, result.ReliabilityScore, precision: 1);
    }

    [Fact]
    public void ReliabilityScore_NoContactNoImages_ReturnsLowerScore()
    {
        // Arrange - No broker info (Contact is computed from BrokerName, etc.)
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Test Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
            // No BrokerName/BrokerPhone/BrokerEmail/BrokerCompany => Contact is null
            // Images is empty by default
        };

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Contact = 50, Images = 70, average = 60
        Assert.Equal(60.0, result.ReliabilityScore, precision: 1);
    }

    [Fact]
    public void ReliabilityScore_HasContactNoImages_Returns75()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.BrokerName = "John Doe"; // This makes Contact non-null
        // Images is empty by default

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Contact = 100, Images = 70, average = 85
        Assert.Equal(85.0, result.ReliabilityScore, precision: 1);
    }

    #endregion

    #region QualityGrade Tests

    [Fact]
    public void CalculateDetailedQualityScore_HighScore_ReturnsGradeA()
    {
        // Arrange - Complete listing should score >= 90, grade A
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CalculateDetailedQualityScore(listing);

        Assert.True(result.OverallScore >= 90, $"Complete listing should score >= 90, got {result.OverallScore}");
        Assert.Equal("A", result.QualityGrade);
    }

    [Fact]
    public void CalculateDetailedQualityScore_QualityGrade_IsValid()
    {
        // Arrange - Minimal listing may get lower score
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Some Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0,
            FirstSeenDate = DateTime.UtcNow.AddDays(-300),
        };

        var result = _sut.CalculateDetailedQualityScore(listing);

        // Assert - Grade should be one of the valid grades
        Assert.Contains(result.QualityGrade, new[] { "A", "B", "C", "D", "F" });
    }

    #endregion

    #region IdentifyQualityIssues Tests

    [Fact]
    public void IdentifyQualityIssues_MissingTitle_ReturnsCriticalIssue()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
        };

        var issues = _sut.IdentifyQualityIssues(listing);

        Assert.Contains(issues, i => i.IssueId == "MISSING_TITLE" && i.Severity == "Critical");
    }

    [Fact]
    public void IdentifyQualityIssues_MissingPrice_ReturnsCriticalIssue()
    {
        var listing = CreateTestBoatListing(id: 1, price: 0);

        var issues = _sut.IdentifyQualityIssues(listing);

        Assert.Contains(issues, i => i.IssueId == "MISSING_PRICE" && i.Severity == "Critical");
    }

    [Fact]
    public void IdentifyQualityIssues_NegativePrice_ReturnsCriticalIssue()
    {
        var listing = CreateTestBoatListing(id: 1, price: -100);

        var issues = _sut.IdentifyQualityIssues(listing);

        Assert.Contains(issues, i => i.IssueId == "MISSING_PRICE" && i.Severity == "Critical");
    }

    [Fact]
    public void IdentifyQualityIssues_CompleteBoat_ReturnsEmptyList()
    {
        // Arrange - Complete boat with valid title and price
        var listing = CreateCompleteBoatListing(id: 1);

        var issues = _sut.IdentifyQualityIssues(listing);

        Assert.Empty(issues);
    }

    [Fact]
    public void IdentifyQualityIssues_BothMissing_ReturnsTwoCriticalIssues()
    {
        // Arrange - Missing title and price (plus Year, Make, Model, Length, Images, Description, Location)
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0,
            FirstSeenDate = DateTime.UtcNow,
        };

        var issues = _sut.IdentifyQualityIssues(listing);

        // Assert - All missing fields are detected: Title, Price (Critical),
        // Year, Make, Model, Length (High), Images, Description, Location (Medium) = 9 total
        Assert.Equal(9, issues.Count);
        Assert.Contains(issues, i => i.IssueId == "MISSING_TITLE");
        Assert.Contains(issues, i => i.IssueId == "MISSING_PRICE");
        // Verify the two critical issues are present
        var criticalIssues = issues.Where(i => i.Severity == nameof(DataQualityAlertSeverity.Critical)).ToList();
        Assert.Equal(2, criticalIssues.Count);
    }

    [Fact]
    public void IdentifyQualityIssues_OrderedByImpactDescending()
    {
        // Arrange - Missing both title and price
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0,
            FirstSeenDate = DateTime.UtcNow,
        };

        var issues = _sut.IdentifyQualityIssues(listing);

        // Assert - Issues should be ordered by impact descending
        Assert.True(issues.Count >= 2);
        for (int i = 0; i < issues.Count - 1; i++)
        {
            Assert.True(issues[i].Impact >= issues[i + 1].Impact,
                $"Issues should be ordered by impact descending. {issues[i].Impact} >= {issues[i + 1].Impact}");
        }
    }

    #endregion

    #region ValidateListingDataIntegrity Tests

    [Fact]
    public void ValidateListingDataIntegrity_ValidData_ReturnsValid()
    {
        // Arrange - Title >= 10 chars, Price > 0, Year in range
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", price: 50000, year: 2020);

        var result = _sut.ValidateListingDataIntegrity(listing);

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
        Assert.True(result.FieldValidation["Title"]);
        Assert.True(result.FieldValidation["Price"]);
        Assert.True(result.FieldValidation["Year"]);
    }

    [Fact]
    public void ValidateListingDataIntegrity_ShortTitle_ReturnsInvalid()
    {
        // Arrange - Title shorter than 10 characters
        var listing = CreateTestBoatListing(id: 1, title: "Boat");

        var result = _sut.ValidateListingDataIntegrity(listing);

        Assert.False(result.IsValid);
        Assert.False(result.FieldValidation["Title"]);
        Assert.Contains(result.Issues, i => i.FieldName == "Title" && i.Severity == "Critical");
    }

    [Fact]
    public void ValidateListingDataIntegrity_EmptyTitle_ReturnsInvalid()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            Year = 2020,
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.ValidateListingDataIntegrity(listing);

        Assert.False(result.IsValid);
        Assert.False(result.FieldValidation["Title"]);
    }

    [Fact]
    public void ValidateListingDataIntegrity_ZeroPrice_ReturnsInvalid()
    {
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", price: 0, year: 2020);

        var result = _sut.ValidateListingDataIntegrity(listing);

        Assert.False(result.IsValid);
        Assert.False(result.FieldValidation["Price"]);
        Assert.Contains(result.Issues, i => i.FieldName == "Price" && i.Severity == "Critical");
    }

    [Fact]
    public void ValidateListingDataIntegrity_InvalidYear_HasMediumIssue()
    {
        // Arrange - Year 1700 is outside valid range (1800 to current+2)
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", price: 50000, year: 1700);

        var result = _sut.ValidateListingDataIntegrity(listing);

        // Assert - Year issue is Medium severity, so IsValid can still be true
        // (IsValid only considers Critical and High severity issues)
        Assert.False(result.FieldValidation["Year"]);
        Assert.Contains(result.Issues, i => i.FieldName == "Year" && i.Severity == "Medium");
    }

    [Fact]
    public void ValidateListingDataIntegrity_NullYear_HasIssue()
    {
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", price: 50000, year: null);

        var result = _sut.ValidateListingDataIntegrity(listing);

        // Assert - Null year is invalid
        Assert.False(result.FieldValidation["Year"]);
    }

    [Fact]
    public void ValidateListingDataIntegrity_ValidationScore_Calculated()
    {
        // Arrange - All valid
        var listing = CreateTestBoatListing(id: 1, title: "2020 Catalina 34 Sailboat", price: 50000, year: 2020);

        var result = _sut.ValidateListingDataIntegrity(listing);

        // Assert - All 3 fields valid, no critical issues
        // Score = (3/3) * 100 - 0 = 100
        Assert.Equal(100.0, result.ValidationScore, precision: 1);
    }

    [Fact]
    public void ValidateListingDataIntegrity_CriticalIssues_ReduceScore()
    {
        // Arrange - Invalid price (Critical) and short title (Critical)
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Short",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 0,
            Year = 2020,
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.ValidateListingDataIntegrity(listing);

        // Assert - 1/3 fields valid = 33.33 base, minus 2 critical * 10 = 13.33
        Assert.True(result.ValidationScore < 100.0);
        Assert.True(result.ValidationScore < 50.0, $"Score with critical issues should be < 50, got {result.ValidationScore}");
    }

    #endregion

    #region FindSimilarListings Tests

    [Fact]
    public void FindSimilarListings_SameBoat_ReturnsMatches()
    {
        // Arrange - Source and candidate have same make, model, similar price and year
        var source = CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020);
        source.City = "San Diego";
        source.State = "CA";

        var candidates = new List<BoatListing>
        {
            CreateTestBoatListing(id: 2, title: "Catalina 34", price: 52000, make: "Catalina", model: "34", year: 2019),
        };
        candidates[0].City = "San Diego";
        candidates[0].State = "CA";

        var result = _sut.FindSimilarListings(source, candidates, 0.5);

        // Assert - Should find the similar listing
        Assert.NotEmpty(result);
        Assert.Contains(result, l => l.Id == 2);
    }

    [Fact]
    public void FindSimilarListings_DifferentBoats_ReturnsEmpty()
    {
        // Arrange - Very different boats
        var source = CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020);

        var candidates = new List<BoatListing>
        {
            CreateTestBoatListing(id: 2, title: "Beneteau 50", price: 500000, make: "Beneteau", model: "Oceanis 50", year: 2005),
        };

        var result = _sut.FindSimilarListings(source, candidates, 0.85);

        // Assert - Should not find any matches at 0.85 threshold
        Assert.Empty(result);
    }

    [Fact]
    public void FindSimilarListings_ExcludesSourceListing()
    {
        // Arrange - Include source in candidates; it should be excluded
        var source = CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020);

        var candidates = new List<BoatListing>
        {
            source, // Same ID should be excluded
            CreateTestBoatListing(id: 2, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020),
        };

        var result = _sut.FindSimilarListings(source, candidates, 0.5);

        // Assert - Should not include the source listing itself
        Assert.DoesNotContain(result, l => l.Id == 1);
    }

    [Fact]
    public void FindSimilarListings_ReturnsMaximum10Results()
    {
        // Arrange - Create many similar candidates
        var source = CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020);
        source.City = "San Diego";
        source.State = "CA";

        var candidates = new List<BoatListing>();
        for (int i = 2; i <= 20; i++)
        {
            var candidate = CreateTestBoatListing(id: i, title: "Catalina 34", price: 50000 + (i * 100), make: "Catalina", model: "34", year: 2020);
            candidate.City = "San Diego";
            candidate.State = "CA";
            candidates.Add(candidate);
        }

        var result = _sut.FindSimilarListings(source, candidates, 0.5);

        // Assert - Should return at most 10
        Assert.True(result.Count <= 10, $"Should return max 10 results, got {result.Count}");
    }

    [Fact]
    public void FindSimilarListings_OrderedByScore()
    {
        // Arrange - Create candidates with varying similarity
        var source = CreateTestBoatListing(id: 1, title: "Catalina 34", price: 50000, make: "Catalina", model: "34", year: 2020);
        source.LengthOverall = 34;

        var candidates = new List<BoatListing>
        {
            // Exact match on make/model but different price
            CreateTestBoatListing(id: 2, title: "Catalina 34", price: 55000, make: "Catalina", model: "34", year: 2020),
            // Different model, same make
            CreateTestBoatListing(id: 3, title: "Catalina 36", price: 50000, make: "Catalina", model: "36", year: 2020),
        };
        candidates[0].LengthOverall = 34;
        candidates[1].LengthOverall = 36;

        var result = _sut.FindSimilarListings(source, candidates, 0.3);

        // Assert - ID 2 (exact make+model match) should rank higher than ID 3
        if (result.Count >= 2)
        {
            var idx2 = result.FindIndex(l => l.Id == 2);
            var idx3 = result.FindIndex(l => l.Id == 3);
            Assert.True(idx2 < idx3, "Exact make/model match should rank higher");
        }
    }

    [Fact]
    public void FindSimilarListings_EmptyCandidates_ReturnsEmpty()
    {
        var source = CreateTestBoatListing(id: 1);
        var candidates = new List<BoatListing>();

        var result = _sut.FindSimilarListings(source, candidates);

        Assert.Empty(result);
    }

    #endregion

    #region CheckComplianceStandards Tests

    [Fact]
    public void CheckComplianceStandards_CompleteData_IsCompliant()
    {
        // Arrange - Has title and price > 0
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CheckComplianceStandards(listing);

        Assert.True(result.IsCompliant);
        Assert.Equal(100.0, result.ComplianceScore, precision: 1);
        Assert.All(result.Checks, c => Assert.True(c.Passed));
    }

    [Fact]
    public void CheckComplianceStandards_MissingTitle_NotCompliant()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.CheckComplianceStandards(listing);

        Assert.False(result.IsCompliant);
        Assert.Contains(result.Checks, c => c.CheckName == "Data Completeness" && !c.Passed);
    }

    [Fact]
    public void CheckComplianceStandards_MissingPrice_NotCompliant()
    {
        var listing = CreateTestBoatListing(id: 1, price: 0);

        var result = _sut.CheckComplianceStandards(listing);

        Assert.False(result.IsCompliant);
    }

    [Fact]
    public void CheckComplianceStandards_ChecksContainStandard()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.CheckComplianceStandards(listing);

        Assert.Contains(result.Checks, c => c.Standard == "BOAT_DATA_STANDARD");
    }

    #endregion

    #region GenerateImprovementSuggestions Tests

    [Fact]
    public void GenerateImprovementSuggestions_MissingImages_SuggestsAddImages()
    {
        var listing = CreateTestBoatListing(id: 1);
        listing.Images = new List<ListingImage>(); // empty

        var result = _sut.GenerateImprovementSuggestions(listing);

        Assert.Contains(result.Suggestions, s => s.SuggestionId == "ADD_IMAGES");
        Assert.Contains(result.Suggestions, s => s.Category == "Media");
    }

    [Fact]
    public void GenerateImprovementSuggestions_MissingTitle_SuggestsAddTitle()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
        };

        var result = _sut.GenerateImprovementSuggestions(listing);

        Assert.Contains(result.Suggestions, s => s.SuggestionId == "ADD_TITLE");
        Assert.Contains(result.Suggestions, s => s.Priority == "High");
    }

    [Fact]
    public void GenerateImprovementSuggestions_CompleteListing_NoSuggestions()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.GenerateImprovementSuggestions(listing);

        Assert.Empty(result.Suggestions);
        Assert.Equal(0.0, result.PotentialScoreImprovement);
    }

    [Fact]
    public void GenerateImprovementSuggestions_PotentialScoreImprovement_SumsImpacts()
    {
        // Arrange - Missing title (25 impact) and images (20 impact)
        var listing = new BoatListing
        {
            Id = 1,
            Title = "",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
        };
        listing.Images = new List<ListingImage>();

        var result = _sut.GenerateImprovementSuggestions(listing);

        // Assert - 25 + 20 = 45
        Assert.Equal(45.0, result.PotentialScoreImprovement, precision: 1);
    }

    #endregion

    #region AssessListingQuality Tests

    [Fact]
    public void AssessListingQuality_ValidListing_ReturnsDataQualityMetric()
    {
        var listing = CreateCompleteBoatListing(id: 42);

        var result = _sut.AssessListingQuality(listing);

        Assert.Equal("BoatListing", result.EntityType);
        Assert.Equal(42, result.EntityId);
        Assert.True(result.QualityScore > 0);
        Assert.True(result.CompletenessScore > 0);
        Assert.True(result.AccuracyScore > 0);
        Assert.True(result.ConsistencyScore > 0);
        Assert.True(result.TimelinessScore >= 0);
        Assert.NotNull(result.Issues);
        Assert.NotNull(result.Recommendations);
        Assert.Equal("System", result.EvaluatedBy);
        Assert.Equal(1, result.Version);
    }

    [Fact]
    public void AssessListingQuality_SetsNextEvaluationDue()
    {
        var listing = CreateCompleteBoatListing(id: 1);

        var result = _sut.AssessListingQuality(listing);

        // Assert - NextEvaluationDue should be ~7 days from now
        Assert.NotNull(result.NextEvaluationDue);
        var expectedDate = DateTime.UtcNow.AddDays(7);
        Assert.True(
            Math.Abs((result.NextEvaluationDue.Value - expectedDate).TotalMinutes) < 5,
            "NextEvaluationDue should be approximately 7 days from now");
    }

    #endregion

    #region AssessListingQualityBatch Tests

    [Fact]
    public void AssessListingQualityBatch_MultipleListings_ReturnsMetricForEach()
    {
        var listings = new List<BoatListing>
        {
            CreateCompleteBoatListing(id: 1),
            CreateCompleteBoatListing(id: 2),
            CreateTestBoatListing(id: 3, price: 0),
        };

        var results = _sut.AssessListingQualityBatch(listings);

        Assert.Equal(3, results.Count);
        Assert.Equal(1, results[0].EntityId);
        Assert.Equal(2, results[1].EntityId);
        Assert.Equal(3, results[2].EntityId);
    }

    #endregion

    #region GenerateQualityReport Tests

    [Fact]
    public void GenerateQualityReport_MultipleListings_CalculatesAverages()
    {
        var listings = new List<BoatListing>
        {
            CreateCompleteBoatListing(id: 1),
            CreateCompleteBoatListing(id: 2),
            CreateTestBoatListing(id: 3, price: 0), // This one has issues
        };

        var previousListings = new List<BoatListing>
        {
            CreateCompleteBoatListing(id: 10),
        };

        var startDate = DateTime.UtcNow.AddDays(-30);
        var endDate = DateTime.UtcNow;

        var result = _sut.GenerateQualityReport(listings, previousListings, startDate, endDate);

        Assert.Equal(3, result.TotalListings);
        Assert.True(result.AverageQualityScore > 0);
        Assert.True(result.ListingsWithIssues > 0); // Listing 3 has missing price
        Assert.Equal(startDate, result.StartDate);
        Assert.Equal(endDate, result.EndDate);
    }

    [Fact]
    public void GenerateQualityReport_EmptyListings_ReturnsZeroAverages()
    {
        var listings = new List<BoatListing>();
        var previousListings = new List<BoatListing>();

        var result = _sut.GenerateQualityReport(listings, previousListings, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow);

        Assert.Equal(0, result.TotalListings);
        Assert.Equal(0, result.AverageQualityScore);
    }

    [Fact]
    public void GenerateQualityReport_TracksQualityScoreBySource()
    {
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, source: "YachtWorld"),
            CreateTestBoatListing(id: 2, source: "BoatTrader"),
        };

        var previousListings = new List<BoatListing>();

        var result = _sut.GenerateQualityReport(listings, previousListings, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow);

        Assert.Contains("YachtWorld", result.QualityScoreBySource.Keys);
        Assert.Contains("BoatTrader", result.QualityScoreBySource.Keys);
    }

    [Fact]
    public void GenerateQualityReport_MostCommonIssues_Top5()
    {
        // Arrange - Listings with various issues
        var listings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 1, price: 0), // Missing price
            CreateTestBoatListing(id: 2, price: 0), // Missing price
        };
        // Add listings with missing title
        listings.Add(new BoatListing
        {
            Id = 3,
            Title = "",
            SourceUrl = "https://example.com/3",
            Source = "Test",
            Price = 50000,
            FirstSeenDate = DateTime.UtcNow,
        });

        var previousListings = new List<BoatListing>();

        var result = _sut.GenerateQualityReport(listings, previousListings, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow);

        Assert.NotNull(result.MostCommonIssues);
        Assert.True(result.MostCommonIssues.Count <= 5);
    }

    [Fact]
    public void GenerateQualityReport_QualityTrend_CalculatesDifference()
    {
        // Arrange - Current period has better quality than previous
        var currentListings = new List<BoatListing>
        {
            CreateCompleteBoatListing(id: 1),
            CreateCompleteBoatListing(id: 2),
        };

        var previousListings = new List<BoatListing>
        {
            CreateTestBoatListing(id: 10, price: 0), // Poor quality
        };

        var result = _sut.GenerateQualityReport(currentListings, previousListings, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow);

        // Assert - Current quality should be higher than previous, so trend > 0
        Assert.True(result.QualityTrend > 0,
            $"Quality trend should be positive when current is better, got {result.QualityTrend}");
    }

    #endregion

    #region AnalyzeQualityTrends Tests

    [Fact]
    public void AnalyzeQualityTrends_ReturnsDimensionTrends()
    {
        var currentListings = new List<BoatListing> { CreateCompleteBoatListing(id: 1) };
        var previousListings = new List<BoatListing> { CreateCompleteBoatListing(id: 2) };
        var startDate = DateTime.UtcNow.AddDays(-30);
        var endDate = DateTime.UtcNow;

        var result = _sut.AnalyzeQualityTrends(currentListings, previousListings, startDate, endDate, 30);

        Assert.NotNull(result.DimensionTrends);
        Assert.Contains("Completeness", result.DimensionTrends.Keys);
        Assert.Contains("Accuracy", result.DimensionTrends.Keys);
        Assert.Contains("Consistency", result.DimensionTrends.Keys);
        Assert.Contains("Timeliness", result.DimensionTrends.Keys);
        Assert.Contains("Reliability", result.DimensionTrends.Keys);
    }

    [Fact]
    public void AnalyzeQualityTrends_SetsAnalysisPeriod()
    {
        var startDate = DateTime.UtcNow.AddDays(-30);
        var endDate = DateTime.UtcNow;
        var currentListings = new List<BoatListing> { CreateCompleteBoatListing(id: 1) };
        var previousListings = new List<BoatListing>();

        var result = _sut.AnalyzeQualityTrends(currentListings, previousListings, startDate, endDate, 30);

        Assert.Equal(startDate, result.AnalysisPeriodStart);
        Assert.Equal(endDate, result.AnalysisPeriodEnd);
        Assert.Equal(1, result.TotalListingsAnalyzed);
    }

    #endregion

    #region Similarity Score Internal Logic Tests

    [Fact]
    public void FindSimilarListings_PartialMakeMatch_LowerScore()
    {
        // Arrange - "Catalina" contains "Catal"
        var source = CreateTestBoatListing(id: 1, make: "Catalina", model: "34", price: 50000, year: 2020);
        var candidates = new List<BoatListing>
        {
            // Partial make match - "Catal" is contained in "Catalina"
            CreateTestBoatListing(id: 2, make: "Catal", model: "34", price: 50000, year: 2020),
            // Exact make match
            CreateTestBoatListing(id: 3, make: "Catalina", model: "34", price: 50000, year: 2020),
        };

        var result = _sut.FindSimilarListings(source, candidates, 0.3);

        // Assert - Exact match (id=3) should rank higher
        if (result.Count >= 2)
        {
            var idx3 = result.FindIndex(l => l.Id == 3);
            var idx2 = result.FindIndex(l => l.Id == 2);
            Assert.True(idx3 < idx2, "Exact make match should rank higher than partial match");
        }
    }

    [Fact]
    public void FindSimilarListings_SameHullMaterial_IncreasesScore()
    {
        var source = CreateTestBoatListing(id: 1, make: "Catalina", model: "34", price: 50000, year: 2020);
        source.HullMaterial = "Fiberglass";

        var candidate1 = CreateTestBoatListing(id: 2, make: "Catalina", model: "34", price: 50000, year: 2020);
        candidate1.HullMaterial = "Fiberglass"; // Same hull

        var candidate2 = CreateTestBoatListing(id: 3, make: "Catalina", model: "34", price: 50000, year: 2020);
        candidate2.HullMaterial = "Steel"; // Different hull

        var candidates = new List<BoatListing> { candidate1, candidate2 };

        var result = _sut.FindSimilarListings(source, candidates, 0.3);

        // Assert - Both should match but candidate with same hull should rank higher
        if (result.Count >= 2)
        {
            var idx2 = result.FindIndex(l => l.Id == 2);
            var idx3 = result.FindIndex(l => l.Id == 3);
            Assert.True(idx2 < idx3, "Same hull material should rank higher");
        }
    }

    [Fact]
    public void FindSimilarListings_SameRigType_IncreasesScore()
    {
        var source = CreateTestBoatListing(id: 1, make: "Catalina", model: "34", price: 50000, year: 2020);
        source.RigType = "Sloop";

        var candidate1 = CreateTestBoatListing(id: 2, make: "Catalina", model: "34", price: 50000, year: 2020);
        candidate1.RigType = "Sloop"; // Same rig

        var candidate2 = CreateTestBoatListing(id: 3, make: "Catalina", model: "34", price: 50000, year: 2020);
        candidate2.RigType = "Ketch"; // Different rig

        var candidates = new List<BoatListing> { candidate1, candidate2 };

        var result = _sut.FindSimilarListings(source, candidates, 0.3);

        if (result.Count >= 2)
        {
            var idx2 = result.FindIndex(l => l.Id == 2);
            var idx3 = result.FindIndex(l => l.Id == 3);
            Assert.True(idx2 < idx3, "Same rig type should rank higher");
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a basic test BoatListing with minimum required fields.
    /// </summary>
    private BoatListing CreateTestBoatListing(
        int id,
        string title = "2020 TestMake TestModel Sailboat",
        decimal price = 50000,
        string make = "TestMake",
        string model = "TestModel",
        int? year = 2020,
        string source = "Test",
        string? city = "San Diego",
        string? state = "CA")
    {
        return new BoatListing
        {
            Id = id,
            Title = title,
            SourceUrl = $"https://example.com/boat/{id}",
            Source = source,
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            LengthOverall = 34,
            City = city,
            State = state,
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
        };
    }

    /// <summary>
    /// Creates a fully complete BoatListing with all fields populated,
    /// including images, broker contact, and description.
    /// This should score high on all quality dimensions.
    /// </summary>
    private BoatListing CreateCompleteBoatListing(int id)
    {
        var listing = new BoatListing
        {
            Id = id,
            Title = "2020 Catalina 34 Sailboat - Excellent Condition",
            SourceUrl = $"https://example.com/boat/{id}",
            Source = "YachtWorld",
            Make = "Catalina",
            Model = "34",
            Year = 2020,
            Price = 85000,
            LengthOverall = 34,
            City = "San Diego",
            State = "CA",
            Country = "USA",
            Description = "Beautiful well-maintained Catalina 34 sailboat with many upgrades. Ready to sail.",
            BrokerName = "John Doe",
            BrokerPhone = "(555) 123-4567",
            BrokerEmail = "john@boats.com",
            BrokerCompany = "Pacific Yachts",
            HullMaterial = "Fiberglass",
            RigType = "Sloop",
            BoatType = "Sailboat",
            Condition = "Excellent",
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
        };

        // Add images - create ListingImage instances with required fields
        listing.Images = new List<ListingImage>
        {
            new ListingImage
            {
                Id = id * 100 + 1,
                BoatListingId = id,
                Url = $"https://example.com/images/{id}/1.jpg",
                IsPrimary = true,
                BoatListing = listing,
            },
            new ListingImage
            {
                Id = id * 100 + 2,
                BoatListingId = id,
                Url = $"https://example.com/images/{id}/2.jpg",
                IsPrimary = false,
                BoatListing = listing,
            },
        };

        return listing;
    }

    #endregion
}
