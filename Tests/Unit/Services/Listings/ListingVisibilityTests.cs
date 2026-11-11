using FluentAssertions;
using SailNexus.Models.Listings;
using SailNexus.Services.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Listings;

/// <summary>
/// S22 (FIND-085): the one listing visibility specification. The expression form (used in EF
/// queries) and the in-memory form (used on already-loaded rows) must agree for every
/// status × viewer combination.
/// </summary>
public sealed class ListingVisibilityTests
{
    private const int OwnerId = 7;
    private const int OtherId = 8;

    public static IEnumerable<object[]> Cases()
    {
        var anonymous = ListingViewer.Anonymous;
        var owner = new ListingViewer(OwnerId, false);
        var other = new ListingViewer(OtherId, false);
        var moderator = new ListingViewer(OtherId, true);
        var moderatorWithoutDomainRow = new ListingViewer(null, true);

        foreach (var (status, isPublic) in new[] { ("Approved", true), ("Pending", false), ("Rejected", false) })
        {
            yield return new object[] { status, "anonymous", anonymous, isPublic };
            yield return new object[] { status, "other", other, isPublic };
            yield return new object[] { status, "owner", owner, true };
            yield return new object[] { status, "moderator", moderator, true };
            yield return new object[] { status, "moderator-no-domain-row", moderatorWithoutDomainRow, true };
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void VisibleTo_ExpressionAndInMemoryFormsAgree(string status, string who, ListingViewer viewer, bool expected)
    {
        var listing = new BoatListing { Title = "t", Source = "s", SourceUrl = "u", Id = 1, SubmissionStatus = status, SubmittedByUserId = OwnerId, IsUserSubmitted = true };

        ListingVisibility.IsVisibleTo(listing, viewer).Should().Be(expected, "{0} listing for {1}", status, who);
        new[] { listing }.AsQueryable().VisibleTo(viewer).Any().Should().Be(expected, "{0} listing for {1} (query form)", status, who);
    }

    [Theory]
    [InlineData("Approved", true)]
    [InlineData("Pending", false)]
    [InlineData("Rejected", false)]
    [InlineData("approved", false)]
    public void Public_IsApprovedOnly(string status, bool expected)
    {
        var listing = new BoatListing { Title = "t", Source = "s", SourceUrl = "u", SubmissionStatus = status };

        new[] { listing }.AsQueryable().PubliclyVisible().Any().Should().Be(expected);
    }

    [Fact]
    public void ScrapedListings_DefaultToPublic()
    {
        // Scraped rows never set SubmissionStatus; the model default must keep them in the public catalogue.
        ListingVisibility.IsVisibleTo(new BoatListing { Title = "t", Source = "s", SourceUrl = "u" }, ListingViewer.Anonymous).Should().BeTrue();
    }

    [Fact]
    public void AnOwnerlessNonApprovedRow_IsNeverMatchedByAViewerWithoutADomainRow()
    {
        var listing = new BoatListing { Title = "t", Source = "s", SourceUrl = "u", SubmissionStatus = "Pending", SubmittedByUserId = null };

        ListingVisibility.IsVisibleTo(listing, new ListingViewer(null, false)).Should().BeFalse();
    }
}
