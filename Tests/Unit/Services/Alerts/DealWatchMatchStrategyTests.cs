using System.Linq;
using System.Text.Json;
using Moq;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using SailNexus.Services.Alerts.Matchers;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Tests for <see cref="DealWatchMatchStrategy"/> — the Pro-gated strategy that
/// fires when a listing's deal score crosses a user's threshold (rising edge on
/// <c>DealScoreChanged</c>) or when a brand-new listing arrives already above
/// threshold (<c>ListingCreated</c>).
///
/// Coverage mirrors the reference SimilarBoatWatch suite: positive match,
/// no-match (below threshold / already above / no crossing), the Pro-gate
/// auto-deactivation path, the criteria filters (condition score, market
/// position, and the AND'd scope: boat types / price / length / locations),
/// malformed criteria, and inactive / paused subscription filtering.
///
/// The strategy reads the incoming <see cref="CatalogDomainEvent"/> from the
/// parameter and the boat from <c>_context.BoatListings</c>; candidate
/// subscriptions come from the same in-memory context the reference suite uses,
/// so a real (InMemory) <c>DbContext</c> + a mocked
/// <see cref="ISubscriptionEnforcementService"/> is the correct harness.
/// </summary>
public class DealWatchMatchStrategyTests : TestBase
{
    private readonly Mock<ISubscriptionEnforcementService> _enforcement = new();
    private readonly Mock<ILogger<DealWatchMatchStrategy>> _logger = new();
    private readonly DealWatchMatchStrategy _sut;

    public DealWatchMatchStrategyTests()
    {
        // Pro gate is open by default; individual tests override for the lapsed case.
        _enforcement
            .Setup(e => e.CanUseAIFeaturesAsync(It.IsAny<int>()))
            .ReturnsAsync(true);

        _sut = new DealWatchMatchStrategy(
            DbContext,
            _enforcement.Object,
            _logger.Object);
    }

    // ---------------------------------------------------------- positive match

    /// <summary>
    /// DealScoreChanged rising-edge + severity matrix. <c>newScore</c> is read
    /// from the event payload's <c>to</c>; the strategy only fires when the
    /// score crosses <c>MinDealScore</c> from below AND lands at/above it.
    /// </summary>
    [Theory]
    // from, to, minDeal, expectedCount, expectedSeverity (ignored when expectedCount == 0)
    [InlineData(40, 80, 80, 1, NotificationSeverity.Notable)]  // inclusive: lands exactly on threshold
    [InlineData(40, 85, 80, 1, NotificationSeverity.Notable)] // normal crossing up
    [InlineData(50, 92, 80, 1, NotificationSeverity.Urgent)]  // crosses to >= 90 -> Urgent
    [InlineData(85, 90, 80, 0, NotificationSeverity.Info)]    // already above threshold -> no crossing, skip
    [InlineData(90, 75, 80, 0, NotificationSeverity.Info)]    // fell below threshold -> skip
    [InlineData(79, 78, 80, 0, NotificationSeverity.Info)]    // below threshold both sides, crossed down -> skip
    public async Task DealScoreChanged_RisingEdge_FiresOnlyOnCrossingUpAndSetsSeverityByScore(
        int from, int to, int minDeal, int expectedCount, NotificationSeverity expectedSeverity)
    {
        var boat = CreateBoat(id: 1, dealScore: to);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = minDeal });
        await SeedAsync(boat, sub);

        var evt = DealScoreChangedEvent(boat.Id, from, to);

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
        if (expectedCount == 1)
        {
            Assert.Equal(expectedSeverity, events[0].Severity);
            Assert.Equal(to, (int)events[0].MatchScore!.Value);
            Assert.Equal(boat.Id, events[0].PrimaryBoatListingId);
            Assert.Contains($"Deal alert", events[0].Title);
            // Rising-edge body must surface the from->to transition and the threshold.
            Assert.Contains($"rose from {from} to {to}", events[0].Body);
            Assert.Contains($"threshold: {minDeal}", events[0].Body);
        }
    }

    [Fact]
    public async Task ListingCreated_AboveThreshold_FiresNotableWithNewListingBody()
    {
        var boat = CreateBoat(id: 2, dealScore: 85);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(ListingCreatedEvent(boat.Id), CancellationToken.None);

        Assert.Single(events);
        Assert.Equal(NotificationSeverity.Notable, events[0].Severity);
        Assert.Equal(85, (int)events[0].MatchScore!.Value);
        Assert.Equal(boat.Id, events[0].PrimaryBoatListingId);
        Assert.Contains("New listing", events[0].Body);
        // No prior score on a fresh listing -> body must NOT claim a "rose from" transition.
        Assert.DoesNotContain("rose from", events[0].Body);
    }

    [Fact]
    public async Task ListingCreated_Above90_FiresUrgent()
    {
        var boat = CreateBoat(id: 3, dealScore: 93);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(ListingCreatedEvent(boat.Id), CancellationToken.None);

        Assert.Single(events);
        Assert.Equal(NotificationSeverity.Urgent, events[0].Severity);
        Assert.Equal(93, (int)events[0].MatchScore!.Value);
    }

    [Fact]
    public async Task ListingCreated_BelowThreshold_DoesNotFire()
    {
        var boat = CreateBoat(id: 4, dealScore: 70);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(ListingCreatedEvent(boat.Id), CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task DealScoreChanged_NoScoreAnywhere_DoesNotFire()
    {
        // boat.DealScore is null AND the payload carries no "to" -> newScore is null -> no match.
        var boat = CreateBoat(id: 5, dealScore: null);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.DealScoreChanged,
            BoatListingId = boat.Id,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = "{}"
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.Empty(events);
    }

    // --------------------------------------------------------------- Pro gate

    [Fact]
    public async Task ProGate_UserLapsed_AutoDeactivatesSubscriptionAndSkipsEvent()
    {
        _enforcement
            .Setup(e => e.CanUseAIFeaturesAsync(7))
            .ReturnsAsync(false);

        var boat = CreateBoat(id: 6, dealScore: 90);
        var sub = DealWatchSub(1, userId: 7, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);

        // Auto-deactivation is staged (not committed) by the strategy — flush, then
        // assert the subscription is deactivated and the audit row is present.
        await DbContext.SaveChangesAsync();

        var reloaded = await DbContext.AlertSubscriptions.FindAsync(sub.Id);
        Assert.NotNull(reloaded);
        Assert.False(reloaded!.IsActive);

        var audit = DbContext.AlertSubscriptionAudits.SingleOrDefault(a => a.AlertSubscriptionId == sub.Id);
        Assert.NotNull(audit);
        Assert.Equal("auto_deactivated", audit!.ChangeType);
        Assert.Equal("pro_subscription_lapsed", audit.Reason);
    }

    // ------------------------------------------------------- criteria filters

    [Theory]
    // conditionScore, minConditionScore, expectedCount
    [InlineData(90, null, 1)]    // no floor -> condition is irrelevant, fires
    [InlineData(90, 70, 1)]      // score comfortably above floor -> fires
    [InlineData(70, 70, 1)]      // inclusive: score == floor -> fires
    [InlineData(69, 70, 0)]      // just below floor -> filtered
    [InlineData(null, 70, 0)]    // score missing when a floor is set -> filtered
    [InlineData(null, null, 1)]  // score missing, no floor -> fires (floor only gates when present)
    public async Task ConditionScoreFloor_GatesOnlyWhenBothPresentAndBelow(
        int? conditionScore, int? minConditionScore, int expectedCount)
    {
        var boat = CreateBoat(id: 10, dealScore: 90, conditionScore: conditionScore.HasValue ? conditionScore.Value : null);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            MinConditionScore = minConditionScore.HasValue ? minConditionScore.Value : null
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    [Theory]
    // boatPosition, criteriaMarketPosition (null = absent filter), expectedCount
    [InlineData(MarketPosition.Undervalued, "undervalued", 1)]
    [InlineData(MarketPosition.Undervalued, "fair", 0)]        // position mismatch -> filtered
    [InlineData(MarketPosition.Fair, "fair", 1)]
    [InlineData(MarketPosition.Overpriced, "any", 1)]          // "any" matches whatever the boat is
    [InlineData(MarketPosition.Overpriced, null, 1)]           // null filter -> no market gating
    [InlineData(MarketPosition.Overpriced, "overpriced", 1)]   // exact match on a non-deal position
    public async Task MarketPositionFilter_GatesByExactPositionOrAny(
        MarketPosition boatPosition, string? criteriaMarketPosition, int expectedCount)
    {
        var boat = CreateBoat(id: 20, dealScore: 90, marketPosition: boatPosition);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            MarketPosition = criteriaMarketPosition
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    // ----------------------------------------------------------- scope filters

    [Theory]
    // criteriaBoatTypes (null = absent), boatType, expectedCount
    [InlineData(null, "Sailboat", 1)]             // no boat-type filter -> fires
    [InlineData(new[] { "Sailboat" }, "Sailboat", 1)]
    [InlineData(new[] { "Motorboat" }, "Sailboat", 0)]   // not in the allowed set -> filtered
    [InlineData(new[] { "sailboat" }, "Sailboat", 1)]    // case-insensitive containment
    public async Task Scope_BoatType_GatesByAllowedSet(string[]? boatTypes, string boatType, int expectedCount)
    {
        var boat = CreateBoat(id: 30, dealScore: 90, boatType: boatType);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            BoatTypes = boatTypes?.ToList()
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    [Theory]
    // minPrice, maxPrice, boatPrice, expectedCount
    [InlineData(null, null, 100000, 1)]      // no price window -> fires
    [InlineData(50000, 150000, 100000, 1)]   // inside window
    [InlineData(50000, 150000, 50000, 1)]    // inclusive lower bound
    [InlineData(50000, 150000, 150000, 1)]   // inclusive upper bound
    [InlineData(50000, 90000, 100000, 0)]    // above max -> filtered
    [InlineData(120000, null, 100000, 0)]    // below min -> filtered
    public async Task Scope_PriceWindow_GatesInclusively(
        int? minPrice, int? maxPrice, int boatPrice, int expectedCount)
    {
        var boat = CreateBoat(id: 40, dealScore: 90, price: boatPrice);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            MinPrice = minPrice.HasValue ? minPrice.Value : null,
            MaxPrice = maxPrice.HasValue ? maxPrice.Value : null
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    [Theory]
    // minLength, maxLength, boatLength, expectedCount
    [InlineData(null, null, 36, 1)]            // no length window -> fires
    [InlineData(30, 40, 36, 1)]                // inside
    [InlineData(30, 40, 30, 1)]                // inclusive lower
    [InlineData(30, 40, 40, 1)]                // inclusive upper
    [InlineData(40, null, 36, 0)]              // below min -> filtered
    [InlineData(30, 35, 36, 0)]                // above max -> filtered
    [InlineData(30, null, null, 0)]            // length missing when a floor is set -> filtered
    public async Task Scope_LengthWindow_GatesInclusively(
        int? minLength, int? maxLength, int? boatLength, int expectedCount)
    {
        var boat = CreateBoat(id: 50, dealScore: 90, length: boatLength.HasValue ? boatLength.Value : null);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            MinLength = minLength.HasValue ? minLength.Value : null,
            MaxLength = maxLength.HasValue ? maxLength.Value : null
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    [Theory]
    // criteriaLocations (null = absent), boat state, expectedCount
    [InlineData(null, "FL", 1)]                  // no location filter -> fires
    [InlineData(new[] { "FL" }, "FL", 1)]        // state contained in criteria -> fires
    [InlineData(new[] { "Fort Lauderdale" }, "FL", 1)]  // city match
    [InlineData(new[] { "Texas" }, "FL", 0)]    // nothing matches -> filtered
    public async Task Scope_Location_GatesByContainedCandidate(string[]? locations, string state, int expectedCount)
    {
        var boat = CreateBoat(id: 60, dealScore: 90, state: state);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            Locations = locations?.ToList()
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Equal(expectedCount, events.Count);
    }

    [Fact]
    public async Task Scope_AllFiltersCombined_MatchingBoat_Fires()
    {
        // Every scope filter set, and the boat satisfies all of them -> fires once.
        var boat = CreateBoat(id: 70, dealScore: 90, price: 120000, length: 38,
            boatType: "Sailboat", city: "Fort Lauderdale", state: "FL");
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            MinConditionScore = 70,
            MarketPosition = "undervalued",
            BoatTypes = new List<string> { "Sailboat" },
            MinPrice = 50000,
            MaxPrice = 200000,
            MinLength = 30,
            MaxLength = 45,
            Locations = new List<string> { "FL" }
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Single(events);
    }

    [Fact]
    public async Task Scope_SingleFilterMismatch_SuppressesAll()
    {
        // Same boat, but the boat-type filter alone rules it out -> no event even
        // though every other filter would pass.
        var boat = CreateBoat(id: 71, dealScore: 90, price: 120000, length: 38,
            boatType: "Sailboat", city: "Fort Lauderdale", state: "FL");
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria
        {
            MinDealScore = 80,
            BoatTypes = new List<string> { "Motorboat" },
            MinPrice = 50000,
            MaxPrice = 200000,
            Locations = new List<string> { "FL" }
        });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    // ------------------------------------------------------ malformed criteria

    [Theory]
    [InlineData("not json at all")]
    [InlineData("")]
    [InlineData("{")]
    public async Task MalformedCriteriaJson_DoesNotThrowAndSkipsSubscription(string criteriaJson)
    {
        var boat = CreateBoat(id: 80, dealScore: 90);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        sub.CriteriaJson = criteriaJson; // overwrite the well-formed JSON
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
        // A malformed sub must NOT be auto-deactivated — it was skipped, not gated.
        var reloaded = await DbContext.AlertSubscriptions.FindAsync(sub.Id);
        Assert.NotNull(reloaded);
        Assert.True(reloaded!.IsActive);
    }

    // ------------------------------------------------------ inactive / paused

    [Fact]
    public async Task InactiveSubscription_DoesNotFire()
    {
        var boat = CreateBoat(id: 90, dealScore: 90);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 }, active: false);
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task PausedSubscription_FutureExpiry_DoesNotFire()
    {
        var boat = CreateBoat(id: 91, dealScore: 90);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 },
            pausedUntil: DateTime.UtcNow.AddHours(1));
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task PausedSubscription_PastExpiry_Fires()
    {
        var boat = CreateBoat(id: 92, dealScore: 90);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 },
            pausedUntil: DateTime.UtcNow.AddHours(-1));
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Single(events);
    }

    // ---------------------------------------------------------- event gating

    [Theory]
    [InlineData(CatalogEventType.PriceChanged)]
    [InlineData(CatalogEventType.ListingRemoved)]
    [InlineData(CatalogEventType.MarketSegmentAggregated)]
    public async Task WrongEventType_DoesNotFire(CatalogEventType eventType)
    {
        var boat = CreateBoat(id: 100, dealScore: 90);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var evt = new CatalogDomainEvent
        {
            EventType = eventType,
            BoatListingId = boat.Id,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = "{}"
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task MissingBoatListingId_DoesNotFire()
    {
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.DealScoreChanged,
            BoatListingId = null,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = "{\"from\":40,\"to\":90}"
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Boat_NotPresentInDatabase_DoesNotFire()
    {
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        // Event references a boat id that was never seeded.
        var events = await _sut.MatchAsync(DealScoreChangedEvent(boatId: 999999, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Boat_Inactive_DoesNotFire()
    {
        var boat = CreateBoat(id: 110, dealScore: 90, active: false);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Boat_Deleted_DoesNotFire()
    {
        var boat = CreateBoat(id: 111, dealScore: 90, deleted: true);
        var sub = DealWatchSub(1, userId: 42, new DealWatchCriteria { MinDealScore = 80 });
        await SeedAsync(boat, sub);

        var events = await _sut.MatchAsync(DealScoreChangedEvent(boat.Id, 40, 90), CancellationToken.None);

        Assert.Empty(events);
    }

    // -------------------------------------------------------------- helpers

    private async Task SeedAsync(BoatListing boat, params AlertSubscription[] subs)
    {
        DbContext.BoatListings.Add(boat);
        DbContext.AlertSubscriptions.AddRange(subs);
        await DbContext.SaveChangesAsync();
    }

    private static BoatListing CreateBoat(
        int id,
        decimal? dealScore = 85m,
        decimal? conditionScore = 90m,
        MarketPosition? marketPosition = MarketPosition.Undervalued,
        decimal price = 100_000m,
        decimal? length = 36m,
        string? boatType = "Sailboat",
        string? city = "Fort Lauderdale",
        string? state = "FL",
        string? country = "US",
        bool active = true,
        bool deleted = false) => new()
    {
        Id = id,
        Title = "Catalina 36",
        SourceUrl = $"https://example.com/boats/{id}",
        Source = "Test",
        Make = "Catalina",
        Model = "36",
        Year = 1995,
        Price = price,
        DealScore = dealScore,
        ConditionScore = conditionScore,
        MarketPosition = marketPosition,
        LengthOverall = length,
        BoatType = boatType,
        City = city,
        State = state,
        Country = country,
        IsActive = active,
        IsDeleted = deleted
    };

    private static AlertSubscription DealWatchSub(
        int subId, int userId, DealWatchCriteria criteria,
        bool active = true, DateTime? pausedUntil = null) => new()
    {
        Id = subId,
        UserId = userId,
        Kind = AlertSubscriptionKind.DealWatch,
        IsActive = active,
        PausedUntil = pausedUntil,
        CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static CatalogDomainEvent DealScoreChangedEvent(int boatId, int from, int to) => new()
    {
        EventType = CatalogEventType.DealScoreChanged,
        BoatListingId = boatId,
        OccurredAt = DateTime.UtcNow,
        PayloadJson = JsonSerializer.Serialize(new { from, to })
    };

    private static CatalogDomainEvent ListingCreatedEvent(int boatId) => new()
    {
        EventType = CatalogEventType.ListingCreated,
        BoatListingId = boatId,
        OccurredAt = DateTime.UtcNow,
        PayloadJson = "{}"
    };
}
