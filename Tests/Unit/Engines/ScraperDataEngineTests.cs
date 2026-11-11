using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// unit tests for ScraperDataEngine - a pure engine for processing scraper data.
/// This engine contains only business logic with NO I/O dependencies (only ILogger).
/// Tests cover: extraction, conversion, validation, deduplication, quality scoring,
/// URL normalization, source name resolution, image validation, and boat matching input creation.
/// </summary>
public class ScraperDataEngineTests : TestBase
{
    private readonly ScraperDataEngine _sut;
    private readonly Mock<ILogger<ScraperDataEngine>> _mockLogger;

    public ScraperDataEngineTests()
    {
        _mockLogger = CreateMockLogger<ScraperDataEngine>();
        _sut = new ScraperDataEngine(_mockLogger.Object);
    }

    #region Constructor Tests

    [Fact]
    public void Constructor_WithValidLogger_CreatesInstance()
    {
        var engine = new ScraperDataEngine(_mockLogger.Object);

        Assert.NotNull(engine);
    }

    [Fact]
    public void Constructor_WithNullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new ScraperDataEngine(null!));
    }

    #endregion

    #region ExtractListingsFromCrawlResult Tests

    [Fact]
    public void ExtractListingsFromCrawlResult_ValidJsonArray_ReturnsListings()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """
            [
                {
                    "title": "2020 Catalina 380",
                    "price": 150000,
                    "make": "Catalina",
                    "model": "380",
                    "year": 2020
                },
                {
                    "title": "2018 Hunter 36",
                    "price": 95000,
                    "make": "Hunter",
                    "model": "36",
                    "year": 2018
                }
            ]
            """
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.True(result.Success, $"Extraction should succeed for valid JSON array. Errors: {string.Join("; ", result.Errors)}");
        Assert.Equal(2, result.ListingsData.Count);
        Assert.Equal("2020 Catalina 380", result.ListingsData[0].Title);
        Assert.Equal(150000m, result.ListingsData[0].Price);
        Assert.Equal("2018 Hunter 36", result.ListingsData[1].Title);
        Assert.Equal(95000m, result.ListingsData[1].Price);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_FailedCrawl_ReturnsError()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = false,
            ErrorMessage = "Connection timeout"
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.False(result.Success, "Failed crawl result should propagate as a failed extraction");
        Assert.NotEmpty(result.Errors);
        Assert.Contains("Crawl4AI reported failure", result.Errors.First());
        Assert.Contains("Connection timeout", result.Errors.First());
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_EmptyContent_ReturnsNoListings()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = null
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.False(result.Success, "Empty/null extracted content should not be considered a successful extraction");
        Assert.Empty(result.ListingsData);
        Assert.Empty(result.Errors);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_WhitespaceContent_ReturnsNoListings()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = "   "
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.False(result.Success, "Whitespace-only content should not produce a successful extraction");
        Assert.Empty(result.ListingsData);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_SingleObject_ReturnsSingleListing()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com/listing/123",
            Success = true,
            ExtractedContent = """
            {
                "title": "2021 Beneteau Oceanis 40.1",
                "price": 325000,
                "make": "Beneteau",
                "model": "Oceanis 40.1",
                "year": 2021
            }
            """
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.True(result.Success, $"Single-object JSON should extract one listing. Errors: {string.Join("; ", result.Errors)}");
        Assert.Single(result.ListingsData);
        Assert.Equal("2021 Beneteau Oceanis 40.1", result.ListingsData[0].Title);
        Assert.Equal(325000m, result.ListingsData[0].Price);
        Assert.Equal("Beneteau", result.ListingsData[0].Make);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_NestedInDataProperty_ExtractsListings()
    {
        // Arrange - JSON object with listings nested under "data" property
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """
            {
                "data": [
                    {
                        "title": "2019 Jeanneau Sun Odyssey 440",
                        "price": 280000,
                        "make": "Jeanneau",
                        "model": "Sun Odyssey 440",
                        "year": 2019
                    },
                    {
                        "title": "2017 Bavaria Cruiser 46",
                        "price": 220000,
                        "make": "Bavaria",
                        "model": "Cruiser 46",
                        "year": 2017
                    }
                ]
            }
            """
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.True(result.Success, $"Listings nested under 'data' property should be extracted. Errors: {string.Join("; ", result.Errors)}");
        Assert.Equal(2, result.ListingsData.Count);
        Assert.Equal("2019 Jeanneau Sun Odyssey 440", result.ListingsData[0].Title);
        Assert.Equal("2017 Bavaria Cruiser 46", result.ListingsData[1].Title);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_NestedInResultsProperty_ExtractsListings()
    {
        // Arrange - JSON object with listings nested under "results" property
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """
            {
                "results": [
                    {
                        "title": "2020 Catalina 315",
                        "price": 125000,
                        "make": "Catalina",
                        "model": "315"
                    }
                ]
            }
            """
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.True(result.Success, $"Listings nested under 'results' property should be extracted. Errors: {string.Join("; ", result.Errors)}");
        Assert.Single(result.ListingsData);
        Assert.Equal("2020 Catalina 315", result.ListingsData[0].Title);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_NestedInListingsProperty_ExtractsListings()
    {
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """
            {
                "listings": [
                    {
                        "title": "2019 Hunter 45",
                        "price": 250000
                    }
                ]
            }
            """
        };

        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        Assert.True(result.Success, $"Listings nested under 'listings' property should be extracted. Errors: {string.Join("; ", result.Errors)}");
        Assert.Single(result.ListingsData);
        Assert.Equal("2019 Hunter 45", result.ListingsData[0].Title);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_InvalidJson_HandlesGracefully()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = "This is not valid JSON { broken"
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert - Should not throw, returns result with empty listings
        Assert.NotNull(result);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_CapturesRawDataSample_ShortContent()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = "Short content"
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.NotNull(result.RawDataSample);
        Assert.Equal("Short content", result.RawDataSample);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_CapturesRawDataSample_LongContent()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = new string('x', 1000)
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.NotNull(result.RawDataSample);
        Assert.True(
            result.RawDataSample.Length <= 503,
            $"Long content should be truncated to <=503 chars (500 + '...'), got {result.RawDataSample.Length}");
        Assert.EndsWith("...", result.RawDataSample);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_WithMediaData_PopulatesMediaCollection()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """[{"title": "Test Boat", "make": "Test", "model": "1"}]""",
            Media = new Dictionary<string, List<Dictionary<string, object>>>
            {
                ["images"] = new List<Dictionary<string, object>>
                {
                    new() { ["src"] = "https://example.com/img1.jpg", ["alt"] = "Boat photo" }
                },
                ["videos"] = new List<Dictionary<string, object>>()
            }
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.NotNull(result.MediaData);
        Assert.Single(result.MediaData.Images);
        Assert.Equal("https://example.com/img1.jpg", result.MediaData.Images[0].Src);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_WithLinksData_PopulatesLinksCollection()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """[{"title": "Test Boat", "make": "Test", "model": "1"}]""",
            Links = new Dictionary<string, List<Dictionary<string, object>>>
            {
                ["internal"] = new List<Dictionary<string, object>>
                {
                    new() { ["href"] = "https://example.com/boats/1", ["text"] = "Boat 1" }
                },
                ["external"] = new List<Dictionary<string, object>>()
            }
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.NotNull(result.LinksData);
        Assert.Single(result.LinksData.Internal);
        Assert.Equal("https://example.com/boats/1", result.LinksData.Internal[0].Href);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_EmptyJsonArray_ReturnsNoListings()
    {
        // Arrange
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = "[]"
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.False(result.Success, "Empty JSON array '[]' should not be considered a successful listings extraction");
        Assert.Empty(result.ListingsData);
    }

    [Fact]
    public void ExtractListingsFromCrawlResult_MultipleListings_ExtractsAllFields()
    {
 // Arrange - Verify field extraction
        var crawlResult = new CrawlResultDto
        {
            Url = "https://example.com",
            Success = true,
            ExtractedContent = """
            [
                {
                    "title": "2020 Catalina 380",
                    "price": 175000,
                    "make": "Catalina",
                    "model": "380",
                    "year": 2020,
                    "length_overall": 38.5,
                    "beam": 12.5,
                    "draft": 6.5,
                    "city": "San Diego",
                    "state": "CA",
                    "country": "USA",
                    "hull_material": "Fiberglass",
                    "rig_type": "Sloop",
                    "engine_type": "Diesel",
                    "condition": "Excellent",
                    "description": "Beautiful cruiser",
                    "broker_name": "Pacific Yachts"
                }
            ]
            """
        };

        // Act
        var result = _sut.ExtractListingsFromCrawlResult(crawlResult);

        // Assert
        Assert.True(result.Success, $"Multi-field extraction should succeed. Errors: {string.Join("; ", result.Errors)}");
        Assert.Single(result.ListingsData);
        var listing = result.ListingsData[0];
        Assert.Equal("2020 Catalina 380", listing.Title);
        Assert.Equal(175000m, listing.Price);
        Assert.Equal("Catalina", listing.Make);
        Assert.Equal("380", listing.Model);
        Assert.Equal(2020, listing.Year);
        Assert.Equal(38.5m, listing.LengthOverall);
        Assert.Equal(12.5m, listing.Beam);
        Assert.Equal(6.5m, listing.Draft);
        Assert.Equal("San Diego", listing.City);
        Assert.Equal("CA", listing.State);
        Assert.Equal("USA", listing.Country);
        Assert.Equal("Fiberglass", listing.HullMaterial);
        Assert.Equal("Sloop", listing.RigType);
        Assert.Equal("Diesel", listing.EngineType);
        Assert.Equal("Excellent", listing.Condition);
        Assert.Equal("Beautiful cruiser", listing.Description);
        Assert.Equal("Pacific Yachts", listing.BrokerName);
    }

    #endregion

    #region ExtractListingsFromRawLlmOutput Tests

    [Fact]
    public void ExtractListingsFromRawLlmOutput_EmptyString_ReturnsEmpty()
    {
        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput("");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_NullString_ReturnsEmpty()
    {
        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(null!);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_WhitespaceString_ReturnsEmpty()
    {
        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput("   ");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_ValidJson_ReturnsListings()
    {
        // Arrange - Direct JSON array
        var rawOutput = """
            [
                {
                    "title": "Hunter 27",
                    "price": 25000,
                    "make": "Hunter",
                    "model": "27"
                }
            ]
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Hunter 27", result[0].Title);
        Assert.Equal(25000m, result[0].Price);
        Assert.Equal("Hunter", result[0].Make);
        Assert.Equal("27", result[0].Model);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_JsonObjectWithBoatsArray_ReturnsListings()
    {
        // Arrange - Strategy 2: JSON object with "boats" property
        var rawOutput = """
            {
                "boats": [
                    {
                        "title": "Catalina 30",
                        "price": 35000,
                        "make": "Catalina",
                        "model": "30"
                    }
                ]
            }
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Catalina 30", result[0].Title);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_JsonObjectWithItemsArray_ReturnsListings()
    {
        // Arrange - Strategy 2: JSON object with "items" property
        var rawOutput = """
            {
                "items": [
                    {
                        "title": "O'Day 25",
                        "price": 12000,
                        "make": "ODay",
                        "model": "25"
                    }
                ]
            }
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_MultipleJsonArrays_ExtractsFirstArrayOnly()
    {
        // Arrange - Verifies the balanced bracket extraction correctly stops at first array
        var rawOutput = """
            Here are the sailboat listings I found:
            [
                {
                    "title": "2020 Catalina 380",
                    "price": 150000,
                    "make": "Catalina",
                    "model": "380"
                },
                {
                    "title": "2019 Beneteau 40",
                    "price": 200000,
                    "make": "Beneteau",
                    "model": "40"
                }
            ]

            Note: The following boats were excluded [due to incomplete data]:
            - Some boat without price
            - Another boat [missing year]
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert - Should extract exactly 2 listings from the first valid JSON array
        Assert.Equal(2, result.Count);
        Assert.Equal("2020 Catalina 380", result[0].Title);
        Assert.Equal("2019 Beneteau 40", result[1].Title);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_NestedBracketsInStrings_ExtractsCorrectly()
    {
        // Arrange - Brackets inside string values should not break extraction
        var rawOutput = """
            [
                {
                    "title": "Catalina 380 [2020 Model]",
                    "price": 150000,
                    "description": "Beautiful boat [excellent condition]"
                }
            ]
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Catalina 380 [2020 Model]", result[0].Title);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_EmptyArray_ReturnsEmptyList()
    {
        // Arrange
        var rawOutput = "Here are the results: []";

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_NoBrackets_ReturnsEmptyList()
    {
        // Arrange
        var rawOutput = "No boats found in the search results.";

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_JsonWithCodeFences_ExtractsListings()
    {
        // Arrange - LLM output with markdown code fences (Strategy 4)
        var rawOutput = """
            Here are the listings:
            ```json
            [
                {
                    "title": "Jeanneau 42",
                    "price": 180000
                }
            ]
            ```
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Jeanneau 42", result[0].Title);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_UnbalancedBrackets_ReturnsEmptyList()
    {
        // Arrange - Malformed JSON with unbalanced brackets
        var rawOutput = "Here's the data: [{ \"title\": \"Boat\"";

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert - Should not crash, returns empty list
        Assert.Empty(result);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_TextWithEmbeddedJson_ExtractsFromText()
    {
        // Arrange - Strategy 3: JSON embedded in surrounding text
        var rawOutput = """
            I found the following boats on the website:

            [{"title": "Pearson 30", "price": 15000, "make": "Pearson", "model": "30"}]

            These are the only results that matched your criteria.
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Pearson 30", result[0].Title);
    }

    [Fact]
    public void ExtractListingsFromRawLlmOutput_JsonObjectWithSailboatsArray_ReturnsListings()
    {
        // Arrange - Strategy 2: JSON object with "sailboats" property
        var rawOutput = """
            {
                "sailboats": [
                    {
                        "title": "Tartan 37",
                        "price": 55000,
                        "make": "Tartan",
                        "model": "37"
                    }
                ]
            }
            """;

        // Act
        var result = _sut.ExtractListingsFromRawLlmOutput(rawOutput);

        // Assert
        Assert.Single(result);
        Assert.Equal("Tartan 37", result[0].Title);
    }

    #endregion

    #region ConvertToBoatListing Tests

    [Fact]
    public void ConvertToBoatListing_ValidData_ReturnsBoatListing()
    {
        // Arrange
        var data = CreateCompleteExtractedListingData();

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com/listing/123");

        // Assert
        Assert.NotNull(listing);
        Assert.Equal("2020 Catalina 380", listing.Title);
        Assert.Equal(175000m, listing.Price);
        Assert.Equal("Catalina", listing.Make);
        Assert.Equal("380", listing.Model);
        Assert.Equal(2020, listing.Year);
        Assert.Equal(38.5m, listing.LengthOverall);
        Assert.Equal(12.5m, listing.Beam);
        Assert.Equal(6.5m, listing.Draft);
        Assert.Equal("San Diego", listing.City);
        Assert.Equal("CA", listing.State);
        Assert.Equal("USA", listing.Country);
        Assert.Equal("Excellent", listing.Condition);
        Assert.Equal("Fiberglass", listing.HullMaterial);
        Assert.Equal("Diesel", listing.EngineType);
        Assert.True(listing.IsActive, "Newly converted BoatListing should default to IsActive=true");
        Assert.False(listing.IsDeleted, "Newly converted BoatListing should default to IsDeleted=false");
        Assert.Null(listing.BoatId); // BoatId is NOT set in conversion
    }

    [Fact]
    public void ConvertToBoatListing_SetsSourceFromUrl()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://www.yachtworld.com/listing/123");

        // Assert
        Assert.Equal("YachtWorld", listing.Source);
    }

    [Fact]
    public void ConvertToBoatListing_SetsSourceFromData_WhenProvided()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Source = "Custom Source"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com/listing/123");

        // Assert
        Assert.Equal("Custom Source", listing.Source);
    }

    [Fact]
    public void ConvertToBoatListing_UsesSourceUrlParameter_WhenDataHasNoSourceUrl()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };
        var sourceUrl = "https://example.com/listing/123";

        // Act
        var listing = _sut.ConvertToBoatListing(data, sourceUrl);

        // Assert
        Assert.Equal(sourceUrl, listing.SourceUrl);
    }

    [Fact]
    public void ConvertToBoatListing_PrefersDataSourceUrl()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            SourceUrl = "https://preferred.com/listing/456"
        };
        var sourceUrl = "https://fallback.com/listing/123";

        // Act
        var listing = _sut.ConvertToBoatListing(data, sourceUrl);

        // Assert
        Assert.Equal("https://preferred.com/listing/456", listing.SourceUrl);
    }

    [Fact]
    public void ConvertToBoatListing_SetsDefaultConfidenceScore()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(0.8m, listing.ConfidenceScore);
    }

    [Fact]
    public void ConvertToBoatListing_UsesProvidedConfidenceScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            ConfidenceScore = 0.95m
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(0.95m, listing.ConfidenceScore);
    }

    [Fact]
    public void ConvertToBoatListing_SetsTimestamps()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };
        var beforeTest = DateTime.UtcNow;

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.True(
            listing.FirstSeenDate >= beforeTest,
            $"FirstSeenDate ({listing.FirstSeenDate:o}) should be >= test start ({beforeTest:o})");
        Assert.True(
            listing.LastSeenDate >= beforeTest,
            $"LastSeenDate ({listing.LastSeenDate:o}) should be >= test start ({beforeTest:o})");
        Assert.True(
            listing.LastUpdatedDate >= beforeTest,
            $"LastUpdatedDate ({listing.LastUpdatedDate:o}) should be >= test start ({beforeTest:o})");
    }

    [Fact]
    public void ConvertToBoatListing_SetsDefaultSubmissionStatus()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("Approved", listing.SubmissionStatus);
    }

    [Fact]
    public void ConvertToBoatListing_NullMake_DefaultsToUnknown()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = null,
            Model = null
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("Unknown", listing.Make);
        Assert.Equal("Unknown", listing.Model);
    }

    [Fact]
    public void ConvertToBoatListing_NullTitle_DefaultsToUnknown()
    {
        // Arrange
        var data = new ExtractedListingData { Title = null };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("Unknown", listing.Title);
    }

    [Fact]
    public void ConvertToBoatListing_WithMediaData_SetsImages()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "Test Boat" };
        var mediaData = new CrawlMediaCollection
        {
            Images = new List<CrawlImageData>
            {
                new() { Src = "https://example.com/img1.jpg", Alt = "Boat exterior" },
                new() { Src = "https://example.com/img2.jpg", Alt = "Boat interior" }
            }
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com", mediaData);

        // Assert
        Assert.Equal(2, listing.Images.Count);
        Assert.Equal("https://example.com/img1.jpg", listing.MainImageUrl);
        var images = listing.Images.ToList();
        Assert.True(images[0].IsPrimary, "First image in collection should be marked as primary");
        Assert.False(images[1].IsPrimary, "Subsequent images should not be marked as primary");
    }

    [Fact]
    public void ConvertToBoatListing_WithDataImages_SetsImages()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Images = new List<string>
            {
                "https://example.com/photo1.jpg",
                "https://example.com/photo2.jpg"
            }
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(2, listing.Images.Count);
        Assert.Equal("https://example.com/photo1.jpg", listing.MainImageUrl);
    }

    [Fact]
    public void ConvertToBoatListing_MediaDataTakesPriorityOverDataImages()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Images = new List<string> { "https://data.com/img.jpg" }
        };
        var mediaData = new CrawlMediaCollection
        {
            Images = new List<CrawlImageData>
            {
                new() { Src = "https://media.com/img.jpg" }
            }
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com", mediaData);

        // Assert - Media data should take priority
        Assert.Equal("https://media.com/img.jpg", listing.MainImageUrl);
    }

    [Fact]
    public void ConvertToBoatListing_NormalizesSourceUrl()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com/boat/?utm_source=google#details"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://fallback.com");

        // Assert - URL should be normalized (no tracking params, no fragment, no trailing slash)
        Assert.DoesNotContain("utm_source", listing.SourceUrl);
        Assert.DoesNotContain("#", listing.SourceUrl);
    }

    [Fact]
    public void ConvertToBoatListing_SetsAllEngineFields()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            EngineType = "Diesel",
            EngineMake = "Yanmar",
            EngineHorsepower = 40,
            EngineYear = 2018,
            EngineHours = 500
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("Diesel", listing.EngineType);
        Assert.Equal("Yanmar", listing.EngineMake);
        Assert.Equal(40, listing.EngineHorsepower);
        Assert.Equal(2018, listing.EngineYear);
        Assert.Equal(500, listing.EngineHours);
    }

    [Fact]
    public void ConvertToBoatListing_SetsAccommodations()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Berths = 6,
            Heads = 2,
            Cabins = 3
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(6, listing.Berths);
        Assert.Equal(2, listing.Heads);
        Assert.Equal(3, listing.Cabins);
    }

    [Fact]
    public void ConvertToBoatListing_SetsCapacities()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            FuelCapacity = 50m,
            WaterCapacity = 100m,
            HoldingTankCapacity = 25m
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(50m, listing.FuelCapacity);
        Assert.Equal(100m, listing.WaterCapacity);
        Assert.Equal(25m, listing.HoldingTankCapacity);
    }

    [Fact]
    public void ConvertToBoatListing_SetsSailDetails()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            RigType = "Sloop",
            MainsailArea = 350m,
            JibArea = 200m,
            TotalSailArea = 550m
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("Sloop", listing.RigType);
        Assert.Equal(350m, listing.MainsailArea);
        Assert.Equal(200m, listing.JibArea);
        Assert.Equal(550m, listing.TotalSailArea);
    }

    [Fact]
    public void ConvertToBoatListing_SetsBrokerInfo()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            BrokerName = "John Smith",
            BrokerCompany = "Pacific Yachts",
            BrokerPhone = "555-1234",
            BrokerEmail = "john@pacificyachts.com"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal("John Smith", listing.BrokerName);
        Assert.Equal("Pacific Yachts", listing.BrokerCompany);
        Assert.Equal("555-1234", listing.BrokerPhone);
        Assert.Equal("john@pacificyachts.com", listing.BrokerEmail);
    }

    #endregion

    #region ValidateAndCleanListingData Tests

    [Fact]
    public void ValidateAndCleanListingData_NullData_ReturnsNull()
    {
        // Act
        var result = _sut.ValidateAndCleanListingData(null!);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_ValidData_ReturnsCleaned()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "2020 Catalina 380",
            Price = 150000,
            Make = "Catalina",
            Model = "380",
            Year = 2020,
            LengthOverall = 38m
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("2020 Catalina 380", result.Title);
        Assert.Equal(150000m, result.Price);
        Assert.Equal("Catalina", result.Make);
        Assert.Equal("380", result.Model);
    }

    [Fact]
    public void ValidateAndCleanListingData_MissingTitle_ReturnsNull()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Price = 150000,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_EmptyTitle_ReturnsNull()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "",
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_WhitespaceTitle_ReturnsNull()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "   ",
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(999)]
    [InlineData(500)]
    [InlineData(0)]
    public void ValidateAndCleanListingData_PriceBelowMinimum_ReturnsNull(decimal price)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = price,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(50000001)]
    [InlineData(100000000)]
    [InlineData(999999999)]
    public void ValidateAndCleanListingData_PriceAboveMaximum_ReturnsNull(decimal price)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = price,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(50000)]
    [InlineData(1000000)]
    [InlineData(50000000)]
    public void ValidateAndCleanListingData_PriceInValidRange_ReturnsData(decimal price)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = price,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(price, result.Price);
    }

    [Fact]
    public void ValidateAndCleanListingData_NullPrice_PassesValidation()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = null,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(1800)]
    [InlineData(1500)]
    public void ValidateAndCleanListingData_YearBefore1900_ReturnsNull(int year)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = year,
            Make = "Classic",
            Model = "Yacht"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_YearTooFarInFuture_ReturnsNull()
    {
        // Arrange
        var futureYear = DateTime.UtcNow.Year + 3;
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = futureYear,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(1900)]
    [InlineData(1950)]
    [InlineData(2000)]
    [InlineData(2020)]
    public void ValidateAndCleanListingData_YearInValidRange_ReturnsData(int year)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = year,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(year, result.Year);
    }

    [Fact]
    public void ValidateAndCleanListingData_YearCurrentPlusTwo_PassesValidation()
    {
        // Arrange
        var twoYearsFromNow = DateTime.UtcNow.Year + 2;
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = twoYearsFromNow,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_NullYear_PassesValidation()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = null,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(5)]
    [InlineData(1)]
    public void ValidateAndCleanListingData_LengthBelowMinimum_ReturnsNull(decimal length)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            LengthOverall = length,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(501)]
    [InlineData(600)]
    [InlineData(1000)]
    public void ValidateAndCleanListingData_LengthAboveMaximum_ReturnsNull(decimal length)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            LengthOverall = length,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(38)]
    [InlineData(100)]
    [InlineData(500)]
    public void ValidateAndCleanListingData_LengthInValidRange_ReturnsData(decimal length)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            LengthOverall = length,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(length, result.LengthOverall);
    }

    [Fact]
    public void ValidateAndCleanListingData_NullLength_PassesValidation()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            LengthOverall = null,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_MissingMake_WithModel_ReturnsData()
    {
        // Arrange - since commit 1a7ec0ce ScraperDataEngine only rejects
        // listings when BOTH make and model are missing. A missing make with
        // a present model should still return cleaned data.
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = null,
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("380", result.Model);
    }

    [Fact]
    public void ValidateAndCleanListingData_EmptyMake_WithModel_ReturnsData()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("380", result.Model);
    }

    [Fact]
    public void ValidateAndCleanListingData_MissingModel_WithMake_ReturnsData()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "Catalina",
            Model = null
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Catalina", result.Make);
    }

    [Fact]
    public void ValidateAndCleanListingData_EmptyModel_WithMake_ReturnsData()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "Catalina",
            Model = ""
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Catalina", result.Make);
    }

    [Fact]
    public void ValidateAndCleanListingData_WhitespaceModel_WithMake_ReturnsData()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "Catalina",
            Model = "   "
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Catalina", result.Make);
    }

    [Fact]
    public void ValidateAndCleanListingData_BothMakeAndModelMissing_ReturnsNull()
    {
        // Arrange - rejection requires BOTH make and model missing AND no
        // extractable make/model from the title.
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = null,
            Model = null
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ValidateAndCleanListingData_LongTitle_TruncatesTo200Chars()
    {
        // Arrange
        var longTitle = new string('A', 300);
        var data = new ExtractedListingData
        {
            Title = longTitle,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(200, result.Title!.Length);
    }

    [Fact]
    public void ValidateAndCleanListingData_TitleExactly200Chars_NotTruncated()
    {
        // Arrange
        var title = new string('A', 200);
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(200, result.Title!.Length);
    }

    [Fact]
    public void ValidateAndCleanListingData_ReturnsClone_NotOriginal()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.NotSame(data, result);
    }

    [Fact]
    public void ValidateAndCleanListingData_AllValidationsPassing_ReturnsCompleteData()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "2020 Catalina 380",
            Price = 175000m,
            Year = 2020,
            LengthOverall = 38m,
            Make = "Catalina",
            Model = "380",
            City = "San Diego",
            State = "CA"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("2020 Catalina 380", result.Title);
        Assert.Equal(175000m, result.Price);
        Assert.Equal(2020, result.Year);
        Assert.Equal(38m, result.LengthOverall);
    }

    [Fact]
    public void ValidateAndCleanListingData_MultipleInvalidFields_ReturnsNullOnFirstFailure()
    {
        // Arrange - price is below minimum
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = 500,
            Year = 1800,
            Make = "Catalina",
            Model = "380"
        };

        // Act
        var result = _sut.ValidateAndCleanListingData(data);

        // Assert
        Assert.Null(result);
    }

    #endregion

    #region DeduplicateListingsByUrl Tests

    [Fact]
    public void DeduplicateListingsByUrl_UniqueUrls_KeepsAll()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://example.com/boat1" },
            new() { SourceUrl = "https://example.com/boat2" },
            new() { SourceUrl = "https://example.com/boat3" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void DeduplicateListingsByUrl_DuplicateUrls_RemovesDuplicates()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://example.com/boat1" },
            new() { SourceUrl = "https://example.com/boat1" },
            new() { SourceUrl = "https://example.com/boat2" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void DeduplicateListingsByUrl_DuplicatesWithDifferentCasing_RemovesDuplicates()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://EXAMPLE.COM/boat1" },
            new() { SourceUrl = "https://example.com/boat1" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Single(result);
    }

    [Fact]
    public void DeduplicateListingsByUrl_DuplicatesWithTrackingParams_RemovesDuplicates()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://example.com/boat1?utm_source=google" },
            new() { SourceUrl = "https://example.com/boat1?fbclid=abc123" },
            new() { SourceUrl = "https://example.com/boat1" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert - All three normalize to same URL
        Assert.Single(result);
    }

    [Fact]
    public void DeduplicateListingsByUrl_ListingsWithoutUrl_UsesSourceUrl()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { Title = "Boat 1" },
            new() { Title = "Boat 2" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com/source");

        // Assert - Both use same sourceUrl, so only one is kept
        Assert.Single(result);
    }

    [Fact]
    public void DeduplicateListingsByUrl_UsesDetailUrlAsFallback()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { DetailUrl = "https://example.com/boat1" },
            new() { DetailUrl = "https://example.com/boat2" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://fallback.com");

        // Assert
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void DeduplicateListingsByUrl_PreservesFirstOccurrence()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://example.com/boat1", Title = "First" },
            new() { SourceUrl = "https://example.com/boat1", Title = "Second" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Single(result);
        Assert.Equal("First", result[0].Title);
    }

    [Fact]
    public void DeduplicateListingsByUrl_EmptyList_ReturnsEmptyList()
    {
        // Arrange
        var listings = new List<ExtractedListingData>();

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void DeduplicateListingsByUrl_DuplicatesWithTrailingSlash_RemovesDuplicates()
    {
        // Arrange
        var listings = new List<ExtractedListingData>
        {
            new() { SourceUrl = "https://example.com/boat1/" },
            new() { SourceUrl = "https://example.com/boat1" }
        };

        // Act
        var result = _sut.DeduplicateListingsByUrl(listings, "https://example.com");

        // Assert
        Assert.Single(result);
    }

    #endregion

    #region CalculateExtractionQuality Tests

    [Fact]
    public void CalculateExtractionQuality_CompleteData_ReturnsHighScore()
    {
        // Arrange
        var data = CreateCompleteExtractedListingData();

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.True(score >= 0.9, $"Expected score >= 0.9 for complete data, got {score}");
    }

    [Fact]
    public void CalculateExtractionQuality_MinimalData_ReturnsLowScore()
    {
        // Arrange
        var data = new ExtractedListingData();

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.Equal(0.0, score);
    }

    [Fact]
    public void CalculateExtractionQuality_TitleOnly_ReturnsPartialScore()
    {
        // Arrange
        var data = new ExtractedListingData { Title = "2020 Beneteau Oceanis 40" };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Title contributes 0.15
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_TitleSetToUnknown_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Unknown",
            Price = 50000
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Only price contributes (0.15)
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_RequiredFieldsOnly_ReturnsAbout65Percent()
    {
        // Arrange - All required fields filled
        var data = new ExtractedListingData
        {
            Title = "2020 Catalina 380",
            Price = 150000,
            Make = "Catalina",
            Model = "380",
            Year = 2020,
            SourceUrl = "https://example.com/listing/123"
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - 0.15+0.15+0.10+0.10+0.10+0.05 = 0.65
        Assert.Equal(0.65, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_WithOptionalFields_ReturnsHigherScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "2020 Catalina 380",
            Price = 150000,
            Make = "Catalina",
            Model = "380",
            Year = 2020,
            SourceUrl = "https://example.com/listing/123",
            LengthOverall = 38.5m,
            City = "San Diego",
            Description = "Beautiful well-maintained sailboat"
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - 0.65 + 0.05 + 0.05 + 0.05 = 0.80
        Assert.Equal(0.80, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_ZeroPrice_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = 0
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_NegativePrice_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Price = -1000
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_YearBefore1900_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Year = 1850
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_WithImages_AddsToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Images = new List<string> { "http://example.com/image1.jpg" }
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Title (0.15) + Images (0.05) = 0.20
        Assert.Equal(0.20, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_EmptyImagesList_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Images = new List<string>()
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_ScoreClampedToMaximum1()
    {
        // Arrange
        var data = CreateCompleteExtractedListingData();

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert
        Assert.True(score <= 1.0, $"Score should not exceed 1.0, got {score}");
    }

    [Fact]
    public void CalculateExtractionQuality_MakeSetToUnknown_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Make = "Unknown"
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Only title contributes (0.15)
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_ModelSetToUnknown_DoesNotContributeToScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            Model = "Unknown"
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Only title contributes (0.15)
        Assert.Equal(0.15, score, 2);
    }

    [Fact]
    public void CalculateExtractionQuality_StateOnly_ContributesToLocationScore()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Test Boat",
            State = "California"
        };

        // Act
        var score = _sut.CalculateExtractionQuality(data);

        // Assert - Title (0.15) + Location (0.05) = 0.20
        Assert.Equal(0.20, score, 2);
    }

    #endregion

    #region GetQualityLevel Tests

    [Theory]
    [InlineData(1.0, "EXCELLENT")]
    [InlineData(0.95, "EXCELLENT")]
    [InlineData(0.9, "EXCELLENT")]
    public void GetQualityLevel_HighScore_ReturnsExcellent(double score, string expectedLevel)
    {
        Assert.Equal(expectedLevel, _sut.GetQualityLevel(score));
    }

    [Theory]
    [InlineData(0.89, "GOOD")]
    [InlineData(0.75, "GOOD")]
    [InlineData(0.7, "GOOD")]
    public void GetQualityLevel_MediumHighScore_ReturnsGood(double score, string expectedLevel)
    {
        Assert.Equal(expectedLevel, _sut.GetQualityLevel(score));
    }

    [Theory]
    [InlineData(0.69, "ACCEPTABLE")]
    [InlineData(0.55, "ACCEPTABLE")]
    [InlineData(0.5, "ACCEPTABLE")]
    public void GetQualityLevel_MediumScore_ReturnsAcceptable(double score, string expectedLevel)
    {
        Assert.Equal(expectedLevel, _sut.GetQualityLevel(score));
    }

    [Theory]
    [InlineData(0.49, "POOR")]
    [InlineData(0.25, "POOR")]
    [InlineData(0.0, "POOR")]
    public void GetQualityLevel_LowScore_ReturnsPoor(double score, string expectedLevel)
    {
        Assert.Equal(expectedLevel, _sut.GetQualityLevel(score));
    }

    [Fact]
    public void GetQualityLevel_ExactBoundary90_ReturnsExcellent()
    {
        Assert.Equal("EXCELLENT", _sut.GetQualityLevel(0.9));
    }

    [Fact]
    public void GetQualityLevel_JustBelow90_ReturnsGood()
    {
        Assert.Equal("GOOD", _sut.GetQualityLevel(0.899));
    }

    #endregion

    #region NormalizeListingUrl Tests

    [Fact]
    public void NormalizeListingUrl_RemovesTrailingSlash()
    {
        // Arrange
        var url = "https://example.com/boat/";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Equal("https://example.com/boat", normalized);
    }

    [Fact]
    public void NormalizeListingUrl_NormalizesProtocol()
    {
        // Arrange
        var url = "HTTPS://WWW.YACHTWORLD.COM/boats/listing/123";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.StartsWith("https://www.yachtworld.com", normalized);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void NormalizeListingUrl_HandlesNull(string? url, string expected)
    {
        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void NormalizeListingUrl_RemovesFragment()
    {
        // Arrange
        var url = "https://example.com/boat#section1";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.DoesNotContain("#", normalized);
    }

    [Theory]
    [InlineData("https://example.com/boat?utm_source=google", "https://example.com/boat")]
    [InlineData("https://example.com/boat?utm_medium=cpc", "https://example.com/boat")]
    [InlineData("https://example.com/boat?utm_campaign=sale", "https://example.com/boat")]
    public void NormalizeListingUrl_RemovesUtmParams(string input, string expected)
    {
        // Act
        var normalized = _sut.NormalizeListingUrl(input);

        // Assert
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("https://example.com/boat?fbclid=abc123")]
    [InlineData("https://example.com/boat?gclid=xyz789")]
    [InlineData("https://example.com/boat?msclkid=def456")]
    public void NormalizeListingUrl_RemovesTrackingParams(string url)
    {
        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Equal("https://example.com/boat", normalized);
    }

    [Fact]
    public void NormalizeListingUrl_PreservesValidQueryParams()
    {
        // Arrange
        var url = "https://example.com/boat?id=123&page=2";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Contains("id=123", normalized);
        Assert.Contains("page=2", normalized);
    }

    [Fact]
    public void NormalizeListingUrl_MixedParams_KeepsOnlyValidParams()
    {
        // Arrange
        var url = "https://example.com/boat?id=123&utm_source=google&page=2";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Contains("id=123", normalized);
        Assert.Contains("page=2", normalized);
        Assert.DoesNotContain("utm_source", normalized);
    }

    [Fact]
    public void NormalizeListingUrl_SortsQueryParams()
    {
        // Arrange
        var url = "https://example.com/boat?z=last&a=first&m=middle";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert - params should be sorted alphabetically
        var queryIndex = normalized.IndexOf('?');
        var query = normalized.Substring(queryIndex + 1);
        var parts = query.Split('&');
        Assert.Equal("a=first", parts[0]);
        Assert.Equal("m=middle", parts[1]);
        Assert.Equal("z=last", parts[2]);
    }

    [Fact]
    public void NormalizeListingUrl_Whitespace_ReturnsEmpty()
    {
        // Act
        var normalized = _sut.NormalizeListingUrl("   ");

        // Assert
        Assert.Equal("", normalized.Trim());
    }

    [Fact]
    public void NormalizeListingUrl_RelativeUrl_ReturnsAsIs()
    {
        // Arrange
        var url = "/boats/listing/123";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Equal("/boats/listing/123", normalized);
    }

    [Fact]
    public void NormalizeListingUrl_InvalidUrl_ReturnsTrimmedInput()
    {
        // Arrange
        var url = "  not a valid url  ";

        // Act
        var normalized = _sut.NormalizeListingUrl(url);

        // Assert
        Assert.Equal("not a valid url", normalized);
    }

    #endregion

    #region GetSourceNameFromUrl Tests

    [Theory]
    [InlineData("https://www.yachtworld.com/boats/123", "YachtWorld")]
    [InlineData("https://yachtworld.com/boats/123", "YachtWorld")]
    [InlineData("http://m.yachtworld.com/boats/123", "YachtWorld")]
    public void GetSourceNameFromUrl_KnownDomain_ReturnsFriendlyName(string url, string expectedSource)
    {
        Assert.Equal(expectedSource, _sut.GetSourceNameFromUrl(url));
    }

    [Theory]
    [InlineData("https://www.boattrader.com/boats/123", "Boat Trader")]
    [InlineData("https://www.boats.com/listing/456", "Boats.com")]
    [InlineData("https://www.sailboatlistings.com/view/789", "Sailboat Listings")]
    [InlineData("https://theyachtmarket.com/yacht/abc", "The Yacht Market")]
    public void GetSourceNameFromUrl_VariousKnownDomains_ReturnsFriendlyNames(string url, string expectedSource)
    {
        Assert.Equal(expectedSource, _sut.GetSourceNameFromUrl(url));
    }

    [Fact]
    public void GetSourceNameFromUrl_UnknownDomain_ReturnsTitleCasedDomain()
    {
        var source = _sut.GetSourceNameFromUrl("https://www.unknown-boats.com/listing/123");
        Assert.Equal("Unknown Boats", source);
    }

    [Fact]
    public void GetSourceNameFromUrl_SubdomainOfKnownDomain_ReturnsFriendlyName()
    {
        var source = _sut.GetSourceNameFromUrl("https://listings.yachtworld.com/boats/123");
        Assert.Equal("YachtWorld", source);
    }

    [Theory]
    [InlineData(null, "Unknown")]
    [InlineData("", "Unknown")]
    [InlineData("   ", "Unknown")]
    public void GetSourceNameFromUrl_NullOrEmpty_ReturnsUnknown(string? url, string expected)
    {
        Assert.Equal(expected, _sut.GetSourceNameFromUrl(url));
    }

    [Fact]
    public void GetSourceNameFromUrl_InvalidUrl_ReturnsUnknown()
    {
        Assert.Equal("Unknown", _sut.GetSourceNameFromUrl("not a valid url"));
    }

    [Fact]
    public void GetSourceNameFromUrl_CraigslistUrl_ReturnsCraigslist()
    {
        Assert.Equal("Craigslist", _sut.GetSourceNameFromUrl("https://seattle.craigslist.org/boats/123"));
    }

    [Fact]
    public void GetSourceNameFromUrl_FacebookMarketplace_ReturnsFacebookMarketplace()
    {
        Assert.Equal("Facebook Marketplace", _sut.GetSourceNameFromUrl("https://www.facebook.com/marketplace/item/123"));
    }

    [Fact]
    public void GetSourceNameFromUrl_EbayUrl_ReturnsEbay()
    {
        Assert.Equal("eBay", _sut.GetSourceNameFromUrl("https://www.ebay.com/itm/123456"));
    }

    #endregion

    #region IsValidImageUrl Tests

    [Theory]
    [InlineData("https://example.com/image.jpg", true)]
    [InlineData("https://example.com/photo.jpeg", true)]
    [InlineData("https://example.com/pic.png", true)]
    [InlineData("https://example.com/image.gif", true)]
    [InlineData("https://example.com/photo.webp", true)]
    public void IsValidImageUrl_ValidImageExtension_ReturnsTrue(string url, bool expected)
    {
        Assert.Equal(expected, _sut.IsValidImageUrl(url));
    }

    [Theory]
    [InlineData("https://cdn.example.com/boats/12345")]
    [InlineData("https://example.com/images/boat")]
    [InlineData("https://example.com/photos/listing")]
    [InlineData("https://cloudinary.com/v1/boats/abc")]
    [InlineData("https://imgix.example.com/boat-photo")]
    public void IsValidImageUrl_UrlWithImageIndicators_ReturnsTrue(string url)
    {
        Assert.True(_sut.IsValidImageUrl(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidImageUrl_NullOrEmpty_ReturnsFalse(string? url)
    {
        Assert.False(_sut.IsValidImageUrl(url));
    }

    [Fact]
    public void IsValidImageUrl_DataUrl_ReturnsFalse()
    {
        Assert.False(_sut.IsValidImageUrl("data:image/png;base64,iVBORw0KGgoAAAANS..."));
    }

    [Fact]
    public void IsValidImageUrl_BlobUrl_ReturnsFalse()
    {
        Assert.False(_sut.IsValidImageUrl("blob:https://example.com/abc123"));
    }

    [Theory]
    [InlineData("https://example.com/pixel.gif")]
    [InlineData("https://example.com/1x1.png")]
    [InlineData("https://example.com/spacer.gif")]
    [InlineData("https://example.com/blank.gif")]
    [InlineData("https://example.com/transparent.png")]
    public void IsValidImageUrl_TrackerImages_ReturnsFalse(string url)
    {
        Assert.False(_sut.IsValidImageUrl(url));
    }

    [Fact]
    public void IsValidImageUrl_RelativeUrl_ReturnsFalse()
    {
        Assert.False(_sut.IsValidImageUrl("/images/boat.jpg"));
    }

    [Fact]
    public void IsValidImageUrl_FtpScheme_ReturnsFalse()
    {
        Assert.False(_sut.IsValidImageUrl("ftp://example.com/image.jpg"));
    }

    [Fact]
    public void IsValidImageUrl_HttpScheme_ReturnsTrue()
    {
        Assert.True(_sut.IsValidImageUrl("http://example.com/image.jpg"));
    }

    #endregion

    #region BuildMatchingInputFromListing Tests

    [Fact]
    public void BuildMatchingInputFromListing_ValidListing_ReturnsInput()
    {
        // Arrange
        var listing = new BoatListing
        {
            Id = 1,
            Title = "2020 Catalina 380",
            SourceUrl = "https://example.com/listing/123",
            Source = "Test",
            Make = "Catalina",
            Model = "380",
            Year = 2020,
            LengthOverall = 38.5m,
            Beam = 12.5m,
            Draft = 6.5m,
            Displacement = 15500m,
            RigType = "Sloop",
            HullMaterial = "Fiberglass",
            KeelType = "Fin",
            Description = "Beautiful cruiser",
        };

        // Act
        var input = _sut.BuildMatchingInputFromListing(listing);

        // Assert
        Assert.NotNull(input);
        Assert.Equal("Catalina", input.Make);
        Assert.Equal("380", input.Model);
        Assert.Equal(2020, input.Year);
        Assert.Equal(38.5m, input.LengthOverall);
        Assert.Equal(12.5m, input.Beam);
        Assert.Equal(6.5m, input.Draft);
        Assert.Equal(15500m, input.Displacement);
        Assert.Equal("Sloop", input.RigType);
        Assert.Equal("Fiberglass", input.HullMaterial);
        Assert.Equal("Fin", input.KeelType);
        Assert.Equal("Beautiful cruiser", input.Description);
        Assert.Equal("https://example.com/listing/123", input.SourceUrl);
        Assert.Equal("Test", input.Source);
    }

    [Fact]
    public void BuildMatchingInputFromListing_ExtractsMakeModelYear()
    {
        // Arrange
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Beneteau Oceanis 41.1",
            SourceUrl = "https://example.com",
            Source = "Test",
            Make = "Beneteau",
            Model = "Oceanis 41.1",
            Year = 2019
        };

        // Act
        var input = _sut.BuildMatchingInputFromListing(listing);

        // Assert
        Assert.Equal("Beneteau", input.Make);
        Assert.Equal("Oceanis 41.1", input.Model);
        Assert.Equal(2019, input.Year);
        Assert.Equal("Beneteau", input.OriginalMake);
        Assert.Equal("Oceanis 41.1", input.OriginalModel);
    }

    [Fact]
    public void BuildMatchingInputFromListing_NullFields_HandlesGracefully()
    {
        // Arrange
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Unknown Boat",
            SourceUrl = "https://example.com",
            Source = "Test"
        };

        // Act
        var input = _sut.BuildMatchingInputFromListing(listing);

        // Assert
        Assert.NotNull(input);
        Assert.True(string.IsNullOrEmpty(input.Make), $"Make should be null/empty for missing source field, got '{input.Make}'");
        Assert.True(string.IsNullOrEmpty(input.Model), $"Model should be null/empty for missing source field, got '{input.Model}'");
        Assert.Null(input.Year);
        Assert.Null(input.LengthOverall);
    }

    [Fact]
    public void BuildMatchingInputFromListing_ZeroLengthOverall_SetsNull()
    {
        // Arrange
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            Make = "Test",
            Model = "1",
            LengthOverall = 0
        };

        // Act
        var input = _sut.BuildMatchingInputFromListing(listing);

        // Assert - Zero length should be treated as null for matching
        Assert.Null(input.LengthOverall);
    }

    [Fact]
    public void BuildMatchingInputFromListing_ZeroBeam_SetsNull()
    {
        // Arrange
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            Make = "Test",
            Model = "1",
            Beam = 0
        };

        // Act
        var input = _sut.BuildMatchingInputFromListing(listing);

        // Assert
        Assert.Null(input.Beam);
    }

    #endregion

    #region UpdateExistingListing Tests

    [Fact]
    public void UpdateExistingListing_UpdatesNonCoreFields()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Original Title",
            SourceUrl = "https://example.com/old",
            Source = "Test",
            Price = 100000,
            Description = "Old description",
            Condition = "Good"
        };

        var updated = new BoatListing
        {
            Title = "New Title",
            SourceUrl = "https://example.com/new",
            Source = "Test",
            Price = 150000,
            Description = "New description",
            Condition = "Excellent"
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert - Title should NOT change (core field)
        Assert.Equal("Original Title", existing.Title);
        // Non-core fields should update
        Assert.Equal(150000, existing.Price);
        Assert.Equal("New description", existing.Description);
        Assert.Equal("Excellent", existing.Condition);
    }

    [Fact]
    public void UpdateExistingListing_PreservesIdAndCoreFields()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 123,
            Title = "Original",
            SourceUrl = "https://example.com/old",
            Source = "Test",
            Make = "OriginalMake",
            Model = "OriginalModel"
        };
        var updated = new BoatListing
        {
            Id = 999,
            Title = "New",
            SourceUrl = "https://example.com/new",
            Source = "Test",
            Price = 100000
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert
        Assert.Equal(123, existing.Id);
        Assert.Equal("Original", existing.Title);
        Assert.Equal("OriginalMake", existing.Make);
        Assert.Equal("OriginalModel", existing.Model);
    }

    [Fact]
    public void UpdateExistingListing_UpdatesLastUpdatedTimestamp()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Old Title",
            SourceUrl = "https://example.com",
            Source = "Test",
            LastUpdatedDate = DateTime.UtcNow.AddDays(-7)
        };
        var updated = new BoatListing
        {
            Title = "Updated",
            SourceUrl = "https://example.com",
            Source = "Test"
        };
        var beforeUpdate = DateTime.UtcNow;

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert
        Assert.True(
            existing.LastUpdatedDate >= beforeUpdate,
            $"LastUpdatedDate ({existing.LastUpdatedDate:o}) should be refreshed to >= update start ({beforeUpdate:o})");
        Assert.True(
            existing.LastSeenDate >= beforeUpdate,
            $"LastSeenDate ({existing.LastSeenDate:o}) should be refreshed to >= update start ({beforeUpdate:o})");
    }

    [Fact]
    public void UpdateExistingListing_SetsIsActiveToTrue()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            IsActive = false
        };
        var updated = new BoatListing
        {
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test"
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert
        Assert.True(existing.IsActive, "Update should reactivate a previously inactive listing (IsActive should be set to true)");
    }

    [Fact]
    public void UpdateExistingListing_HigherConfidence_Updates()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            ConfidenceScore = 0.5m
        };
        var updated = new BoatListing
        {
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            ConfidenceScore = 0.9m
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert
        Assert.Equal(0.9m, existing.ConfidenceScore);
    }

    [Fact]
    public void UpdateExistingListing_LowerConfidence_KeepsExisting()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            ConfidenceScore = 0.9m
        };
        var updated = new BoatListing
        {
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            ConfidenceScore = 0.5m
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert - Should keep higher confidence
        Assert.Equal(0.9m, existing.ConfidenceScore);
    }

    [Fact]
    public void UpdateExistingListing_EmptyUpdatedFields_PreservesExistingValues()
    {
        // Arrange
        var existing = new BoatListing
        {
            Id = 1,
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test",
            Description = "Existing description",
            Condition = "Good",
            BrokerName = "John"
        };
        var updated = new BoatListing
        {
            Title = "Test",
            SourceUrl = "https://example.com",
            Source = "Test"
            // All other fields null/empty
        };

        // Act
        _sut.UpdateExistingListing(existing, updated);

        // Assert - Existing non-null fields are preserved
        Assert.Equal("Existing description", existing.Description);
        Assert.Equal("Good", existing.Condition);
        Assert.Equal("John", existing.BrokerName);
    }

    #endregion

    #region ParseExtractedContent Tests

    [Fact]
    public void ParseExtractedContent_NullDictionary_ReturnsNull()
    {
        // Act
        var result = _sut.ParseExtractedContent(null!);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ParseExtractedContent_EmptyDictionary_ReturnsNull()
    {
        // Act
        var result = _sut.ParseExtractedContent(new Dictionary<string, object>());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ParseExtractedContent_ValidDictionary_ReturnsExtractedData()
    {
        // Arrange
        var content = new Dictionary<string, object>
        {
            { "title", "2020 Catalina 380" },
            { "price", 150000 },
            { "make", "Catalina" },
            { "model", "380" },
            { "year", 2020 }
        };

        // Act
        var result = _sut.ParseExtractedContent(content);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("2020 Catalina 380", result.Title);
        Assert.Equal(150000m, result.Price);
        Assert.Equal("Catalina", result.Make);
        Assert.Equal("380", result.Model);
        Assert.Equal(2020, result.Year);
    }

    #endregion

    #region ExtractLengthFromText Tests (via ConvertToBoatListing)

    [Theory]
    [InlineData("1991 Tripp 36", 36)]
    [InlineData("Hunter 27 Tall Rig", 27)]
    [InlineData("Catalina 30", 30)]
    [InlineData("Beneteau 45", 45)]
    [InlineData("Island Packet 38", 38)]
    public void ConvertToBoatListing_ExtractsLengthFromModelNumber(string title, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Test",
            Model = title.Split(' ').Last()
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Theory]
    [InlineData("38 feet sailboat", 38)]
    [InlineData("45.5 ft yacht", 45.5)]
    [InlineData("36ft sloop", 36)]
    public void ConvertToBoatListing_ExtractsLengthFromFeetNotation(string title, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Unknown",
            Model = "Unknown"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Theory]
    [InlineData("11m sailing yacht", 36.1)]
    [InlineData("12 meters cruiser", 39.4)]
    [InlineData("10m boat", 32.8)]
    public void ConvertToBoatListing_ConvertsMetersToFeet(string title, decimal expectedLengthApprox)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Unknown",
            Model = "Unknown"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.NotNull(listing.LengthOverall);
        Assert.InRange(listing.LengthOverall.Value, expectedLengthApprox - 0.5m, expectedLengthApprox + 0.5m);
    }

    [Fact]
    public void ConvertToBoatListing_LengthProvided_DoesNotOverwrite()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "1991 Tripp 36",
            LengthOverall = 40m,
            Make = "Tripp",
            Model = "36"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(40m, listing.LengthOverall);
    }

    [Theory]
    [InlineData("5 feet dinghy")]
    [InlineData("300 feet mega yacht")]
    [InlineData("8ft tender")]
    public void ConvertToBoatListing_InvalidLengthRange_ReturnsZero(string title)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Unknown",
            Model = "Unknown"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(0m, listing.LengthOverall);
    }

    [Theory]
    [InlineData("10 feet sailboat", 10)]
    [InlineData("200 ft yacht", 200)]
    public void ConvertToBoatListing_BoundaryLengths_AreAccepted(string title, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = title,
            Make = "Unknown",
            Model = "Unknown"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData("38", 38)]
    [InlineData("42", 42)]
    [InlineData("Oceanis 41", 41)]
    public void ConvertToBoatListing_ExtractsLengthFromModelName(string model, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Beautiful Sailboat",
            Make = "Beneteau",
            Model = model
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Fact]
    public void ConvertToBoatListing_NoLengthAnywhere_ReturnsZero()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Beautiful sailboat for sale",
            Make = "Unknown",
            Model = "Classic"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(0m, listing.LengthOverall);
    }

    [Fact]
    public void ConvertToBoatListing_ExtractsLengthFromDescription_AsLastResort()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Beautiful Sailboat",
            Make = "Unknown",
            Model = "Classic",
            Description = "This is a wonderful 36 foot cruiser with many features"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(36m, listing.LengthOverall);
    }

    [Theory]
    [InlineData("LOA: 38", 38)]
    [InlineData("Length: 42", 42)]
    [InlineData("Length Overall: 45", 45)]
    [InlineData("LOA = 35", 35)]
    public void ConvertToBoatListing_ExtractsLengthFromLoaInDescription(string description, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Sailboat",
            Make = "Unknown",
            Model = "Unknown",
            Description = description
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Theory]
    [InlineData("This is a 36-foot sailboat", 36)]
    [InlineData("Beautiful 42 foot cruiser", 42)]
    public void ConvertToBoatListing_ExtractsLengthFromFootPattern(string description, decimal expectedLength)
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "Sailboat",
            Make = "Unknown",
            Model = "Unknown",
            Description = description
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(expectedLength, listing.LengthOverall);
    }

    [Fact]
    public void ConvertToBoatListing_DescriptionTooLong_OnlySearchesFirst500Chars()
    {
        // Arrange
        var padding = new string('x', 600);
        var data = new ExtractedListingData
        {
            Title = "Sailboat",
            Make = "Unknown",
            Model = "Unknown",
            Description = padding + "LOA: 42 feet"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert - Should not find the length
        Assert.Equal(0m, listing.LengthOverall);
    }

    [Fact]
    public void ConvertToBoatListing_DecimalFeetValue_PreservesDecimal()
    {
        // Arrange
        var data = new ExtractedListingData
        {
            Title = "45.5 ft sailboat",
            Make = "Unknown",
            Model = "Unknown"
        };

        // Act
        var listing = _sut.ConvertToBoatListing(data, "https://example.com");

        // Assert
        Assert.Equal(45.5m, listing.LengthOverall);
    }

    #endregion

    #region Helper Methods

    private static ExtractedListingData CreateCompleteExtractedListingData()
    {
        return new ExtractedListingData
        {
            Title = "2020 Catalina 380",
            Price = 175000,
            Make = "Catalina",
            Model = "380",
            Year = 2020,
            SourceUrl = "https://example.com/listing/123",
            LengthOverall = 38.5m,
            Beam = 12.5m,
            Draft = 6.5m,
            City = "San Diego",
            State = "CA",
            Country = "USA",
            Description = "Beautiful well-maintained coastal cruiser",
            Condition = "Excellent",
            HullMaterial = "Fiberglass",
            EngineType = "Diesel",
            Images = new List<string>
            {
                "https://example.com/image1.jpg",
                "https://example.com/image2.jpg"
            }
        };
    }

    private static ExtractedListingData CreateMinimalExtractedListingData()
    {
        return new ExtractedListingData
        {
            Title = "Test Boat",
            Price = 50000,
            Make = "TestMake",
            Model = "TestModel",
            Year = 2020,
            SourceUrl = "https://example.com/listing/minimal",
            Source = "Test",
        };
    }

    #endregion

    #region ConvertToBoatListing - New Field Mapping Tests

    [Fact]
    public void ConvertToBoatListing_MapsLatitudeLongitude()
    {
        var data = CreateMinimalExtractedListingData();
        data.Latitude = 25.7617m;
        data.Longitude = -80.1918m;

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal(25.7617m, result.Latitude);
        Assert.Equal(-80.1918m, result.Longitude);
    }

    [Fact]
    public void ConvertToBoatListing_MapsDesignerAndEngineModel()
    {
        var data = CreateMinimalExtractedListingData();
        data.Designer = "Bruce Farr";
        data.EngineModel = "3GM30F";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Bruce Farr", result.Designer);
        Assert.Equal("3GM30F", result.EngineModel);
    }

    [Fact]
    public void ConvertToBoatListing_SellerNameFallback()
    {
        var data = CreateMinimalExtractedListingData();
        data.BrokerName = null;
        data.SellerName = "Bob's Boats";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Bob's Boats", result.BrokerName);
    }

    [Fact]
    public void ConvertToBoatListing_SellerNameNotOverwriteBrokerName()
    {
        var data = CreateMinimalExtractedListingData();
        data.BrokerName = "Original Broker";
        data.SellerName = "Different Seller";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Original Broker", result.BrokerName);
    }

    [Fact]
    public void ConvertToBoatListing_TotalPowerFallback()
    {
        var data = CreateMinimalExtractedListingData();
        data.EngineHorsepower = null;
        data.TotalPower = 75;

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal(75, result.EngineHorsepower);
    }

    [Fact]
    public void ConvertToBoatListing_FuelTypeFallback()
    {
        var data = CreateMinimalExtractedListingData();
        data.EngineType = null;
        data.FuelType = "Diesel";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Diesel", result.EngineType);
    }

    [Fact]
    public void ConvertToBoatListing_BoatClassFallback()
    {
        var data = CreateMinimalExtractedListingData();
        data.HullConfiguration = null;
        data.BoatClass = "Catamaran";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Catamaran", result.HullConfiguration);
    }

    [Fact]
    public void ConvertToBoatListing_SafetyEquipmentFallback()
    {
        var data = CreateMinimalExtractedListingData();
        data.Safety = null;
        data.SafetyEquipment = new List<string> { "Life raft" };

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal(new List<string> { "Life raft" }, result.Safety);
    }

    [Fact]
    public void ConvertToBoatListing_ParsesCombinedLocation()
    {
        var data = CreateMinimalExtractedListingData();
        data.City = null;
        data.State = null;
        data.Location = "Charleston, SC, United States";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal("Charleston", result.City);
        Assert.Equal("SC", result.State);
        Assert.Equal("United States", result.Country);
    }

    [Fact]
    public void ConvertToBoatListing_ParsesEngineInfoHP()
    {
        var data = CreateMinimalExtractedListingData();
        data.EngineHorsepower = null;
        data.EngineType = null;
        data.EngineInfo = "Yanmar 3GM30F 27HP diesel";

        var result = _sut.ConvertToBoatListing(data, "https://example.com/listing");

        Assert.Equal(27, result.EngineHorsepower);
        Assert.Equal("Diesel", result.EngineType);
    }

    #endregion

    #region UpdateExistingListing - Fill Gaps Tests

    [Fact]
    public void UpdateExistingListing_FillsAllGaps()
    {
        var existing = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            Make = "Catalina",
            Model = "380",
            Price = 100000m,
            IsActive = true,
        };

        var updated = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            City = "Miami",
            State = "FL",
            Country = "US",
            Latitude = 25.76m,
            Longitude = -80.19m,
            EngineType = "Diesel",
            EngineMake = "Yanmar",
            EngineModel = "3GM30F",
            EngineHorsepower = 27,
            EngineYear = 2000,
            EngineHours = 997,
            HullMaterial = "Fiberglass",
            HullConfiguration = "Monohull",
            KeelType = "Fin keel",
            RigType = "Sloop",
            Berths = 6,
            Heads = 2,
            Cabins = 3,
            FuelCapacity = 30m,
            WaterCapacity = 130m,
            HoldingTankCapacity = 18m,
            TotalSailArea = 600m,
            Designer = "Bruce Farr",
            BrokerCompany = "Test Brokerage",
            BoatType = "Sailboat",
            Price = 100000m,
        };

        _sut.UpdateExistingListing(existing, updated);

        Assert.Equal("Miami", existing.City);
        Assert.Equal("FL", existing.State);
        Assert.Equal("US", existing.Country);
        Assert.Equal(25.76m, existing.Latitude);
        Assert.Equal(-80.19m, existing.Longitude);
        Assert.Equal("Diesel", existing.EngineType);
        Assert.Equal("Yanmar", existing.EngineMake);
        Assert.Equal("3GM30F", existing.EngineModel);
        Assert.Equal(27, existing.EngineHorsepower);
        Assert.Equal(2000, existing.EngineYear);
        Assert.Equal(997, existing.EngineHours);
        Assert.Equal("Fiberglass", existing.HullMaterial);
        Assert.Equal("Monohull", existing.HullConfiguration);
        Assert.Equal("Fin keel", existing.KeelType);
        Assert.Equal("Sloop", existing.RigType);
        Assert.Equal(6, existing.Berths);
        Assert.Equal(2, existing.Heads);
        Assert.Equal(3, existing.Cabins);
        Assert.Equal(30m, existing.FuelCapacity);
        Assert.Equal(130m, existing.WaterCapacity);
        Assert.Equal(18m, existing.HoldingTankCapacity);
        Assert.Equal(600m, existing.TotalSailArea);
        Assert.Equal("Bruce Farr", existing.Designer);
        Assert.Equal("Test Brokerage", existing.BrokerCompany);
        Assert.Equal("Sailboat", existing.BoatType);
    }

    [Fact]
    public void UpdateExistingListing_DoesNotOverwriteExistingValues()
    {
        var existing = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            Make = "Catalina",
            Model = "380",
            Price = 100000m,
            IsActive = true,
            City = "Annapolis",
            State = "MD",
            EngineType = "Diesel",
            HullMaterial = "Fiberglass",
            Designer = "Original Designer",
        };

        var updated = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com",
            Source = "Test",
            City = "Miami",
            State = "FL",
            EngineType = "Gasoline",
            HullMaterial = "Steel",
            Designer = "New Designer",
            Price = 100000m,
        };

        _sut.UpdateExistingListing(existing, updated);

        // These should NOT be overwritten
        Assert.Equal("Annapolis", existing.City);
        Assert.Equal("MD", existing.State);
        Assert.Equal("Diesel", existing.EngineType);
        Assert.Equal("Fiberglass", existing.HullMaterial);
        Assert.Equal("Original Designer", existing.Designer);
    }

    [Fact]
    public void UpdateExistingListing_AlwaysUpdatesEngineHours()
    {
        var existing = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com/1",
            Source = "Test",
            EngineHours = 500,
            Price = 100000m,
        };

        var updated = new BoatListing
        {
            Title = "Test Boat",
            SourceUrl = "https://example.com/1",
            Source = "Test",
            EngineHours = 997,
            Price = 100000m,
        };

        _sut.UpdateExistingListing(existing, updated);

        Assert.Equal(997, existing.EngineHours);
    }

    #endregion

    #region Helper Method Tests

    [Fact]
    public void ParseNumericWithUnits_MetersToFeet()
    {
        var result = ScraperDataEngine.ParseNumericWithUnits("12.5 meters");
        Assert.NotNull(result);
        Assert.True(
            Math.Abs(result.Value - 41.01m) < 0.1m,
            $"12.5 meters should convert to ~41.01 feet (within 0.1), got {result.Value}");
    }

    [Fact]
    public void ParseNumericWithUnits_PoundsPassThrough()
    {
        var result = ScraperDataEngine.ParseNumericWithUnits("1500 lbs");
        Assert.NotNull(result);
        Assert.Equal(1500m, result.Value);
    }

    [Fact]
    public void ParseNumericWithUnits_CommaFormatted()
    {
        var result = ScraperDataEngine.ParseNumericWithUnits("1,500");
        Assert.NotNull(result);
        Assert.Equal(1500m, result.Value);
    }

    [Fact]
    public void ParseNumericWithUnits_NullReturnsNull()
    {
        Assert.Null(ScraperDataEngine.ParseNumericWithUnits(null));
    }

    [Fact]
    public void ParseNumericWithUnits_EmptyReturnsNull()
    {
        Assert.Null(ScraperDataEngine.ParseNumericWithUnits(""));
    }

    [Fact]
    public void ParseNumericWithUnits_KgToLbs()
    {
        var result = ScraperDataEngine.ParseNumericWithUnits("5000 kg");
        Assert.NotNull(result);
        Assert.True(
            Math.Abs(result.Value - 11023.1m) < 1m,
            $"5000 kg should convert to ~11023.1 lbs (within 1.0), got {result.Value}");
    }

    [Fact]
    public void ParseNumericWithUnits_LitersToGallons()
    {
        var result = ScraperDataEngine.ParseNumericWithUnits("150 liters");
        Assert.NotNull(result);
        Assert.True(
            Math.Abs(result.Value - 39.6m) < 0.2m,
            $"150 liters should convert to ~39.6 gallons (within 0.2), got {result.Value}");
    }

    [Fact]
    public void NormalizeSellerType_PrivateSeller()
    {
        Assert.Equal("Private", ScraperDataEngine.NormalizeSellerType("private seller"));
    }

    [Fact]
    public void NormalizeSellerType_Dealer()
    {
        Assert.Equal("Dealer", ScraperDataEngine.NormalizeSellerType("dealership"));
    }

    [Fact]
    public void NormalizeSellerType_Broker()
    {
        Assert.Equal("Broker", ScraperDataEngine.NormalizeSellerType("yacht broker"));
    }

    [Fact]
    public void NormalizeSellerType_NullReturnsNull()
    {
        Assert.Null(ScraperDataEngine.NormalizeSellerType(null));
    }

    [Fact]
    public void NormalizeSellerType_UnknownPassesThrough()
    {
        Assert.Equal("Commercial", ScraperDataEngine.NormalizeSellerType("Commercial"));
    }

    [Fact]
    public void ParseLocationString_ThreePartsSetsAll()
    {
        var listing = new BoatListing { Title = "Test", SourceUrl = "https://example.com/1", Source = "Test" };
        ScraperDataEngine.ParseLocationString("Fort Lauderdale, FL, United States", listing);
        Assert.Equal("Fort Lauderdale", listing.City);
        Assert.Equal("FL", listing.State);
        Assert.Equal("United States", listing.Country);
    }

    [Fact]
    public void ParseLocationString_StripsZipCode()
    {
        var listing = new BoatListing { Title = "Test", SourceUrl = "https://example.com/1", Source = "Test" };
        ScraperDataEngine.ParseLocationString("Miami, FL 33133", listing);
        Assert.Equal("Miami", listing.City);
        Assert.Equal("FL", listing.State);
    }

    [Fact]
    public void ParseLocationString_DoesNotOverwriteExisting()
    {
        var listing = new BoatListing { Title = "Test", SourceUrl = "https://example.com/1", Source = "Test", City = "Existing City" };
        ScraperDataEngine.ParseLocationString("New City, NY", listing);
        Assert.Equal("Existing City", listing.City);
        Assert.Equal("NY", listing.State);
    }

    [Fact]
    public void ParseEngineInfoFallback_ExtractsHPAndType()
    {
        var listing = new BoatListing { Title = "Test", SourceUrl = "https://example.com/1", Source = "Test" };
        ScraperDataEngine.ParseEngineInfoFallback("Yanmar 3GM30F 27HP diesel", listing);
        Assert.Equal(27, listing.EngineHorsepower);
        Assert.Equal("Diesel", listing.EngineType);
    }

    [Fact]
    public void ParseEngineInfoFallback_DoesNotOverwriteExisting()
    {
        var listing = new BoatListing { Title = "Test", SourceUrl = "https://example.com/1", Source = "Test", EngineHorsepower = 50, EngineType = "Gasoline" };
        ScraperDataEngine.ParseEngineInfoFallback("Yanmar 27HP diesel", listing);
        Assert.Equal(50, listing.EngineHorsepower);
        Assert.Equal("Gasoline", listing.EngineType);
    }

    #endregion
}
