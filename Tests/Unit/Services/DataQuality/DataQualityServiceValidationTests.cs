using SailNexus.Models.Listings;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// Boundary tests for <see cref="DataQualityService.ValidateListingAsync"/>: a
/// pure, deterministic, DB-free rule engine whose constructor takes an
/// (unused-by-this-method) <c>SailboatNexusContext</c> and <c>ILogger</c>.
///
/// A fully-valid listing scores exactly 100 with no issues; each test mutates
/// a single field and asserts the exact named-penalty issue AND that the score
/// drops by precisely the documented constant. The 49/50 description and
/// 9/10 title pairs pin the boundary operator (strict &lt;, not &lt;=) against
/// the real code — see DataQualityService.cs lines 84 and 120.
/// </summary>
public class DataQualityServiceValidationTests : TestBase
{
    /// <summary>
    /// A listing that trips NO validation rule: title ≥ 10 chars, 0 &lt; price
    /// ≤ 10,000,000, a location (via City), description exactly 50 chars
    /// (the boundary), make/model present, a plausible year, and one image.
    /// This scores exactly <c>InitialQualityScore</c> = 100.
    /// </summary>
    private static BoatListing CreateFullyValidListing()
    {
        var listing = new BoatListing
        {
            Id = 1,
            Title = "Valid Sailing Yacht for Sale",   // 28 chars, ≥ 10
            SourceUrl = "https://example.com/boat/1",
            Source = "YachtWorld",
            Price = 150_000m,                         // 0 < price ≤ 10_000_000
            City = "Annapolis",                       // satisfies Location
            State = "MD",
            Description = new string('a', 50),        // exactly MinDescriptionLength
            Make = "Catalina",
            Model = "30",
            Year = 2020,                              // 1800 ≤ 2020 ≤ now+2
            LengthOverall = 30m                       // > 0
        };

        // ListingImage carries a `required` back-reference to its BoatListing,
        // so the image is built against the listing before being added.
        listing.Images.Add(new ListingImage
        {
            Url = "https://example.com/boat/1.jpg",
            BoatListing = listing
        });

        return listing;
    }

    private DataQualityService CreateService()
        => new(DbContext, CreateMockLogger<DataQualityService>().Object);

    [Fact]
    public async Task ValidateListingAsync_FullScore_ForFullyValidListing()
    {
        var sut = CreateService();
        var report = await sut.ValidateListingAsync(CreateFullyValidListing());

        Assert.Empty(report.Issues);
        Assert.Equal(100, report.QualityScore);
        Assert.True(report.PassesValidation);
    }

    [Fact]
    public async Task ValidateListingAsync_MissingTitle_EmptyTitle_Scores80()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Title = "";                            // null/empty → PenaltyMissingTitle (20)

        var report = await sut.ValidateListingAsync(listing);

        Assert.Contains("Title is required", report.Issues);
        Assert.Equal(100 - 20, report.QualityScore);   // 80
    }

    [Fact]
    public async Task ValidateListingAsync_ShortTitle_NineChars_Scores90()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Title = "123456789";                   // 9 chars → PenaltyShortTitle (10)

        var report = await sut.ValidateListingAsync(listing);

        Assert.Contains("Title is too short", report.Issues);
        Assert.Equal(100 - 10, report.QualityScore);   // 90
    }

    [Fact]
    public async Task ValidateListingAsync_TitleAtMinLength_TenChars_NoTitleIssue()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Title = "1234567890";                  // 10 chars → boundary is `<`, passes

        var report = await sut.ValidateListingAsync(listing);

        Assert.DoesNotContain("Title is too short", report.Issues);
        Assert.DoesNotContain("Title is required", report.Issues);
        Assert.Equal(100, report.QualityScore);
    }

    [Fact]
    public async Task ValidateListingAsync_InvalidPrice_ZeroPrice_Scores75()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Price = 0m;                            // ≤ 0 → PenaltyInvalidPrice (25)

        var report = await sut.ValidateListingAsync(listing);

        Assert.Contains("Price must be greater than zero", report.Issues);
        Assert.Equal(100 - 25, report.QualityScore);   // 75
    }

    [Fact]
    public async Task ValidateListingAsync_ExcessivePrice_AboveThreshold_Scores95()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Price = 10_000_001m;                   // > 10_000_000 → PenaltyExcessivePrice (5)

        var report = await sut.ValidateListingAsync(listing);

        Assert.Contains("Price seems unusually high", report.Issues);
        Assert.Equal(100 - 5, report.QualityScore);    // 95
    }

    [Fact]
    public async Task ValidateListingAsync_DescriptionAtMinLength_FortyNineChars_Scores90()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Description = new string('a', 49);     // < 50 → PenaltyShortDescription (10)

        var report = await sut.ValidateListingAsync(listing);

        Assert.Contains("Description is too brief", report.Issues);
        Assert.Equal(100 - 10, report.QualityScore);   // 90
    }

    [Fact]
    public async Task ValidateListingAsync_DescriptionAtMinLength_ExactlyFiftyChars_NoDescriptionIssue()
    {
        var sut = CreateService();
        var listing = CreateFullyValidListing();
        listing.Description = new string('a', 50);     // == 50 → boundary is `<`, passes

        var report = await sut.ValidateListingAsync(listing);

        Assert.DoesNotContain("Description is too brief", report.Issues);
        Assert.DoesNotContain("Description is missing", report.Issues);
        Assert.Equal(100, report.QualityScore);
    }
}
