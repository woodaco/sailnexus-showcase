using System.Linq;
using System.Text.Json;
using Moq;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using SailNexus.Services.Alerts.Matchers;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Tests for <see cref="DreamBoatWatchMatchStrategy"/> — the iteration-2
/// counterpart to <c>UserFavoriteBoat</c>. A user who has favorited a boat
/// MODEL gets notified when a NEWLY-LISTED listing matches the dream boat's
/// <c>Make</c> (+ optional <c>Model</c> substring) and any price / year /
/// length guards.
///
/// Coverage mirrors the reference <c>SimilarBoatWatchMatchStrategyTests</c>
/// suite where the shape is compatible: positive match, no-match, malformed
/// criteria, and inactive / paused / kind-scoped subscription filtering.
/// Adds the four guard tests (MaxPrice / MinYear / MaxYear / Min|MaxLengthFeet)
/// and the event-type / listing-id early-exits, which the reference suite does
/// not exercise (it has no ListingCreated gate).
///
/// The strategy reads the incoming <see cref="CatalogDomainEvent"/> from the
/// parameter and the boat from <c>_context.BoatListings</c>; candidate
/// subscriptions come from the same in-memory context the reference suite uses,
/// so a real (InMemory) <c>DbContext</c> + a mocked logger is the correct harness.
/// </summary>
public class DreamBoatWatchMatchStrategyTests : TestBase
{
    private readonly Mock<ILogger<DreamBoatWatchMatchStrategy>> _logger = new();
    private readonly DreamBoatWatchMatchStrategy _sut;

    public DreamBoatWatchMatchStrategyTests()
    {
        _sut = new DreamBoatWatchMatchStrategy(DbContext, _logger.Object);
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    private async Task<IReadOnlyList<NotificationEvent>> MatchAsync(int boatId)
    {
        var evt = new CatalogDomainEvent
        {
            Id = 100,
            EventType = CatalogEventType.ListingCreated,
            BoatListingId = boatId,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = "{}"
        };
        return await _sut.MatchAsync(evt, CancellationToken.None);
    }

    private async Task<IReadOnlyList<NotificationEvent>> MatchWithEventAsync(int? boatId, CatalogEventType eventType)
    {
        var evt = new CatalogDomainEvent
        {
            Id = 100,
            EventType = eventType,
            BoatListingId = boatId,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = "{}"
        };
        return await _sut.MatchAsync(evt, CancellationToken.None);
    }

    private BoatListing SeedBoat(string make, string? model, int id = 10, decimal price = 75_000m,
        int? year = 2015, decimal? lengthOverall = 36.5m, string? city = "Annapolis",
        string? state = "MD", string? country = "US", string? currency = "USD")
    {
        var boat = new BoatListing
        {
            Title = $"Test Boat {id}",
            SourceUrl = $"https://yachtworld.com/listing/{id}",
            Source = "YachtWorld",
            ExternalListingId = $"YW-{id}",
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            Currency = currency,
            LengthOverall = lengthOverall,
            City = city,
            State = state,
            Country = country,
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            IsActive = true
        };
        DbContext.BoatListings.Add(boat);
        DbContext.SaveChanges();
        return boat;
    }

    private void SeedSub(string criteriaJson, AlertSubscriptionKind kind = AlertSubscriptionKind.DreamBoatWatch,
        bool isActive = true, DateTime? pausedUntil = null)
    {
        DbContext.AlertSubscriptions.Add(new AlertSubscription
        {
            UserId = 1,
            Kind = kind,
            Name = "DreamBoat Watch",
            IsActive = isActive,
            PausedUntil = pausedUntil,
            RequiresProTier = false,
            CriteriaJson = criteriaJson,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        DbContext.SaveChanges();
    }

    private string CriteriaJson(DreamBoatWatchCriteria criteria)
        => JsonSerializer.Serialize(criteria, CriteriaSerializer.Options);

    // ---------------------------------------------------------------------
    // Make + Model matching
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Matches_When_MakeAndModelMatch()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
        var e = events[0];
        Assert.Equal(1, e.UserId);
        Assert.Equal(CatalogEventType.ListingCreated, e.TriggerEventType);
        Assert.Equal(NotificationSeverity.Notable, e.Severity);
        Assert.NotNull(e.PayloadJson);

        var payload = JsonDocument.Parse(e.PayloadJson);
        Assert.Equal(boat.Id, payload.RootElement.GetProperty("boat").GetProperty("id").GetInt32());
        Assert.Equal("Catalina", payload.RootElement.GetProperty("dreamMake").GetString());
        Assert.Equal("36", payload.RootElement.GetProperty("dreamModel").GetString());
    }

    [Fact]
    public async Task Matches_When_ModelIsSubstringOfListingModel()
    {
        // "36" should hit "36 MkII" — substring match, case-insensitive.
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "catalina", Model = "MKII" }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    [Fact]
    public async Task Matches_When_NoModelCriteria()
    {
        // No model on the criteria → any model for that make matches ("watch all Catalinas").
        var boat = SeedBoat("Catalina", "42");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina" }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    [Fact]
    public async Task Matches_When_ListingHasNoModelAndCriteriaHasNoModel()
    {
        var boat = SeedBoat("Beneteau", model: null);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Beneteau" }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    // ---------------------------------------------------------------------
    // No-match cases
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Does_Not_Match_When_ModelDoesNotMatch()
    {
        var boat = SeedBoat("Catalina", "42");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Does_Not_Match_When_MakeDoesNotMatch()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Beneteau", Model = "36" }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Does_Not_Match_When_ListingMakeIsNull()
    {
        var boat = SeedBoat(make: null, model: "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Does_Not_Match_When_ListingMakeIsEmpty()
    {
        var boat = SeedBoat(make: "   ", model: "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    // ---------------------------------------------------------------------
    // Event-type / listing-id early exits
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Skips_When_EventIsPriceChanged()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchWithEventAsync(boat.Id, CatalogEventType.PriceChanged);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Skips_When_EventIsDealScoreChanged()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        var events = await MatchWithEventAsync(boat.Id, CatalogEventType.DealScoreChanged);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Skips_When_BoatListingIdIsNull()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));

        // ListingCreated but no boat id → nothing to load → no match.
        var events = await MatchWithEventAsync(null, CatalogEventType.ListingCreated);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Skips_When_NoSubscriptions()
    {
        var boat = SeedBoat("Catalina", "36 MkII");

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    // ---------------------------------------------------------------------
    // Guard filters
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Respects_MaxPrice()
    {
        // 100k listing vs a 90k cap → rejected.
        var boat = SeedBoat("Catalina", "36 MkII", price: 100_000m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MaxPrice = 90_000m }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task MaxPrice_BoundaryInclusive_When_PriceEqualsCap()
    {
        // Guard rejects only when price STRICTLY exceeds the cap (boat.Price > MaxPrice).
        var boat = SeedBoat("Catalina", "36 MkII", price: 90_000m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MaxPrice = 90_000m }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    [Fact]
    public async Task Respects_MinYear()
    {
        // 2010 boat vs a 2015 minimum → rejected.
        var boat = SeedBoat("Catalina", "36 MkII", year: 2010);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MinYear = 2015 }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Respects_MaxYear()
    {
        // 2022 boat vs a 2020 maximum → rejected.
        var boat = SeedBoat("Catalina", "36 MkII", year: 2022);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MaxYear = 2020 }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Respects_MinLengthFeet()
    {
        // 34ft boat vs a 35ft minimum → rejected.
        var boat = SeedBoat("Catalina", "36 MkII", lengthOverall: 34m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MinLengthFeet = 35m }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Respects_MaxLengthFeet()
    {
        // 42ft boat vs a 40ft maximum → rejected.
        var boat = SeedBoat("Catalina", "36 MkII", lengthOverall: 42m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36", MaxLengthFeet = 40m }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Matches_When_AllGuardsPass()
    {
        // Every guard set, every value inside the allowed range → matches.
        var boat = SeedBoat("Catalina", "36 MkII", price: 75_000m, year: 2015, lengthOverall: 36.5m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria
        {
            Make = "Catalina",
            Model = "36",
            MaxPrice = 100_000m,
            MinYear = 2000,
            MaxYear = 2025,
            MinLengthFeet = 30m,
            MaxLengthFeet = 45m
        }));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    [Fact]
    public async Task Guard_Does_Not_Override_MakeMismatch()
    {
        // Even with generous guards, a make mismatch still blocks.
        var boat = SeedBoat("Hunter", "36", price: 50_000m, year: 2018, lengthOverall: 36m);
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria
        {
            Make = "Catalina",
            Model = "36",
            MaxPrice = 100_000m,
            MinYear = 2000,
            MaxYear = 2025
        }));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    // ---------------------------------------------------------------------
    // Malformed criteria
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Skips_When_SubscriptionCriteriaMalformed()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        // Not valid JSON at all → SafeDeserialize returns null → malformed branch.
        SeedSub("not valid json");

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
        // Malformed → a warning should have been logged (not a crash).
        // FormattedLogValues.ToString() renders the interpolated message, so we
        // assert on the rendered state. (The null-forgiving operator — not ?—
        // is what's allowed inside a Moq expression-tree lambda.)
        _logger.Verify(l => l.Log(
            LogLevel.Warning,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("malformed")),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()));
    }

    [Fact]
    public async Task Skips_When_SubscriptionCriteriaIsEmpty()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub("");

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Skips_When_SubscriptionCriteriaIsWrongShape()
    {
        // Valid JSON but a different Kind's shape (BoatWatch payload). Deserializes
        // to an empty DreamBoatWatchCriteria (all defaults) — skipped via the
        // empty-make check, NOT the malformed branch. Must not crash.
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub("""{"boatListingId":999,"maxPrice":50000,"condition":"Good"}""");

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    // ---------------------------------------------------------------------
    // Subscription lifecycle
    // ---------------------------------------------------------------------

    [Fact]
    public async Task Skips_InactiveSubscription()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }), isActive: false);

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Skips_PausedSubscription()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }),
            pausedUntil: DateTime.UtcNow.AddHours(1));

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Matches_When_PausedUntilExpired()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }),
            pausedUntil: DateTime.UtcNow.AddHours(-1));

        var events = await MatchAsync(boat.Id);

        Assert.Single(events);
    }

    // ---------------------------------------------------------------------
    // Kind scoping
    // ---------------------------------------------------------------------

    [Fact]
    public async Task OnlyDreamBoatWatchSubscriptionsMatch()
    {
        var boat = SeedBoat("Catalina", "36 MkII");
        // A BoatWatch subscription with the same make/model shape must NOT be
        // picked up by the DreamBoatWatch matcher (kind-scoped).
        SeedSub("""{"boatListingId":10,"maxPrice":200000,"condition":"Good"}""", kind: AlertSubscriptionKind.BoatWatch);

        var events = await MatchAsync(boat.Id);

        Assert.Empty(events);
    }

    [Fact]
    public async Task Fires_For_EveryMatchingDreamSubscription()
    {
        // Two active DreamBoatWatch subscriptions both match → two events.
        var boat = SeedBoat("Catalina", "36 MkII");
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina", Model = "36" }));
        SeedSub(CriteriaJson(new DreamBoatWatchCriteria { Make = "Catalina" }));

        var events = await MatchAsync(boat.Id);

        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.Equal(1, e.UserId));
    }
}
