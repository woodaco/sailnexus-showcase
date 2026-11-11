using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Services.Search;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Search;

/// <summary>
/// Tests for <see cref="SearchFilterService"/> (the <c>BoatListing</c> search path) —
/// specifically the <c>recentpricereduction</c> ("Recent Price Drops") sort arm.
///
/// Distinct from <c>Tests/Unit/Services/SearchFilterServiceTests</c> (one directory up),
/// which covers the full sort/filter surface. This file pins the arm the deals page
/// (frontend/src/routes/app/deals/+page.svelte) sends and the direction contract:
/// the arm reduces by <c>max(PriceHistories.Price) - Price</c>, and an OMitted
/// direction defaults to descending (biggest drop first) — the deals page's
/// non-price default — while an explicit <c>asc</c> reverses it.
///
/// Every case runs against an in-memory EF Core context so the ORDER BY is
/// evaluated through the same translation path production uses.
/// </summary>
[Trait("Category", "Unit")]
public class SearchFilterServiceTests
{
    private static readonly DateTime WindowBase = DateTime.UtcNow;

    private static IEnumerable<BoatListing> Fixtures()
    {
        // Current prices are deliberately equal so the recorded drop is the ONLY
        // thing that can distinguish the ordering.
        //
        //   boat 1: current 50k, history [60k @ -10d]  -> reduction 10k (biggest drop)
        //   boat 2: current 50k, history [55k @ -5d]   -> reduction  5k (smaller drop)
        //   boat 3: current 50k, no history            -> MinValue sentinel (no drop)
        yield return new BoatListing
        {
            Id = 1,
            Title = "Big drop",
            Price = 50_000m,
            Source = "Test",
            SourceUrl = "https://example.test/1",
            IsActive = true,
            LastUpdatedDate = WindowBase.AddDays(-3),
            PriceHistories = new List<PriceHistory>
            {
                new() { Id = 101, Price = 60_000m, RecordedDate = WindowBase.AddDays(-10) }
            }
        };
        yield return new BoatListing
        {
            Id = 2,
            Title = "Small drop",
            Price = 50_000m,
            Source = "Test",
            SourceUrl = "https://example.test/2",
            IsActive = true,
            LastUpdatedDate = WindowBase.AddDays(-1),
            PriceHistories = new List<PriceHistory>
            {
                new() { Id = 201, Price = 55_000m, RecordedDate = WindowBase.AddDays(-5) }
            }
        };
        yield return new BoatListing
        {
            Id = 3,
            Title = "No history",
            Price = 50_000m,
            Source = "Test",
            SourceUrl = "https://example.test/3",
            IsActive = true,
            LastUpdatedDate = WindowBase.AddDays(-2),
            PriceHistories = new List<PriceHistory>()
        };
    }

    private static IQueryable<BoatListing> BuildQuery(params BoatListing[] listings)
    {
        var context = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"RecentPriceReduction_{Guid.NewGuid()}").Options);
        context.BoatListings.AddRange(listings);
        context.SaveChanges();
        return context.BoatListings.AsQueryable();
    }

    private static int[] Ids(IEnumerable<BoatListing> listings) => listings.Select(l => l.Id).ToArray();

    /// <summary>
    /// The merge-bar assertion: with an omitted (null) direction, a boat with a
    /// PriceHistory row inside the 30-day window sorts AHEAD of one with no history.
    /// </summary>
    [Fact]
    public void ApplySorting_RecentPriceReduction_NullDirection_OrdersDropBoatAheadOfNoHistory()
    {
        var query = BuildQuery(
            new BoatListing { Id = 1, Title = "Drop", Price = 50_000m, Source = "Test", SourceUrl = "https://example.test/1", IsActive = true, LastUpdatedDate = WindowBase,
                PriceHistories = new List<PriceHistory> { new() { Id = 11, Price = 60_000m, RecordedDate = WindowBase.AddDays(-10) } } },
            new BoatListing { Id = 2, Title = "No history", Price = 50_000m, Source = "Test", SourceUrl = "https://example.test/2", IsActive = true, LastUpdatedDate = WindowBase,
                PriceHistories = new List<PriceHistory>() });

        var result = new SearchFilterService().ApplySorting(query, "recentpricereduction", null);

        Assert.Equal(new[] { 1, 2 }, Ids(result.ToList()));
    }

    [Fact]
    public void ApplySorting_RecentPriceReduction_Desc_OrdersLargestDropFirstAndSinksNoHistory()
    {
        var query = BuildQuery(Fixtures().ToArray());

        var result = new SearchFilterService().ApplySorting(query, "recentpricereduction", "desc");

        // Biggest drop (10k), then smaller drop (5k), then no-history sentinel last.
        Assert.Equal(new[] { 1, 2, 3 }, Ids(result.ToList()));
    }

    [Fact]
    public void ApplySorting_RecentPriceReduction_ExplicitAsc_ReversesDropOrder()
    {
        var query = BuildQuery(Fixtures().ToArray());

        var result = new SearchFilterService().ApplySorting(query, "recentpricereduction", "asc");

        // No-history sentinel first, then smaller drop, then the biggest drop.
        Assert.Equal(new[] { 3, 2, 1 }, Ids(result.ToList()));
    }
}
