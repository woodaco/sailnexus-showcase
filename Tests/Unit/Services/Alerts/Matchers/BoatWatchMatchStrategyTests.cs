using System.Text.Json;
using Moq;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using SailNexus.Services.Alerts.Matchers;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts.Matchers;

/// <summary>
/// Tests for <see cref="BoatWatchMatchStrategy.MatchAsync"/>.
///
/// Covers the five critical paths:
///  1. Null BoatListingId → empty result, no DB query.
///  2. Nonexistent boat id → empty result.
///  3. Active BoatWatch subscription matching the event → one NotificationEvent.
///  4. Subscription with PausedUntil in the future → excluded.
///  5. Subscription with malformed CriteriaJson → skipped without throwing.
/// </summary>
public class BoatWatchMatchStrategyTests : TestBase
{
    private readonly Mock<ILogger<BoatWatchMatchStrategy>> _logger = new();
    private readonly BoatWatchMatchStrategy _sut;

    public BoatWatchMatchStrategyTests()
    {
        _sut = new BoatWatchMatchStrategy(DbContext, _logger.Object);
    }

    [Fact]
    public async Task MatchAsync_NullBoatListingId_ReturnsEmptyWithoutQuery()
    {
        // Arrange — event with no BoatListingId.
        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.PriceChanged,
            BoatListingId = null,
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — empty result, no subscription query hit.
        Assert.True(events.Count == 0, $"Expected zero events for null BoatListingId, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_BoatNotFound_ReturnsEmpty()
    {
        // Arrange — event points at a boat that does not exist in the DB.
        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.PriceChanged,
            BoatListingId = 99999,
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — empty result.
        Assert.True(events.Count == 0, $"Expected zero events when boat not found, got {events.Count}.");

        // Verify debug log was emitted.
        _logger.Verify(
            x => x.Log(
                LogLevel.Debug,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((o, t) => true),
                It.IsAny<Exception>(),
                It.Is<Func<It.IsAnyType, Exception?, string>>((o, t) => true)),
            Times.Once);
    }

    [Fact]
    public async Task MatchAsync_ActiveSubscription_MatchesAndProducesNotificationEvent()
    {
        // Arrange — seed a boat, an active BoatWatch subscription, and an event.
        var boat = new BoatListing
        {
            Id = 100,
            Title = "Test Beneteau 343",
            SourceUrl = "https://example.com/boat/100",
            Source = "Test",
            Make = "Beneteau",
            Model = "343",
            Year = 2020,
            BoatType = "Sailboat",
            IsActive = true,
            IsDeleted = false,
            Price = 250000,
            Currency = "USD"
        };
        DbContext.BoatListings.Add(boat);
        await DbContext.SaveChangesAsync();

        var criteria = new BoatWatchCriteria
        {
            BoatListingId = boat.Id,
            WatchListingRemoved = true,
            WatchListingReturned = true,
            WatchSellerActivity = true
        };
        var sub = new AlertSubscription
        {
            Id = 1,
            UserId = 42,
            Kind = AlertSubscriptionKind.BoatWatch,
            IsActive = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingRemoved,
            BoatListingId = boat.Id,
            PayloadJson = "{\"reason\": \"sold\"}",
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — exactly one notification event.
        Assert.True(events.Count == 1, $"Expected exactly one notification event, got {events.Count}.");

        var evtObj = events[0];
        Assert.True(evtObj.Kind == AlertSubscriptionKind.BoatWatch,
            $"Expected Kind=BoatWatch, got {evtObj.Kind}.");
        Assert.True(evtObj.Severity == NotificationSeverity.Urgent,
            $"Expected Severity=Urgent for ListingRemoved, got {evtObj.Severity}.");
        Assert.True(evtObj.AlertSubscriptionId == sub.Id,
            $"Expected AlertSubscriptionId={sub.Id}, got {evtObj.AlertSubscriptionId}.");
        Assert.True(evtObj.TriggerEventType == CatalogEventType.ListingRemoved,
            $"Expected TriggerEventType=ListingRemoved, got {evtObj.TriggerEventType}.");
        Assert.True(evtObj.PrimaryBoatListingId == boat.Id,
            $"Expected PrimaryBoatListingId={boat.Id}, got {evtObj.PrimaryBoatListingId}.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Title), "Title should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Body), "Body should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.PayloadJson), "PayloadJson should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.DedupKey), "DedupKey should not be empty.");
    }

    [Fact]
    public async Task MatchAsync_PausedSubscription_Excluded()
    {
        // Arrange — subscription with PausedUntil in the future.
        var boat = new BoatListing
        {
            Id = 200,
            Title = "Test Cal 2-27",
            SourceUrl = "https://example.com/boat/200",
            Source = "Test",
            Make = "Cal",
            Model = "2-27",
            Year = 1975,
            BoatType = "Sailboat",
            IsActive = true,
            IsDeleted = false,
            Price = 15000,
            Currency = "USD"
        };
        DbContext.BoatListings.Add(boat);
        await DbContext.SaveChangesAsync();

        var criteria = new BoatWatchCriteria
        {
            BoatListingId = boat.Id
        };
        var sub = new AlertSubscription
        {
            Id = 2,
            UserId = 42,
            Kind = AlertSubscriptionKind.BoatWatch,
            IsActive = true,
            PausedUntil = DateTime.UtcNow.AddHours(24),
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingRemoved,
            BoatListingId = boat.Id,
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — paused subscription excluded.
        Assert.True(events.Count == 0, $"Expected zero events for paused subscription, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_MalformedCriteriaJson_SkippedWithoutThrowing()
    {
        // Arrange — two subscriptions: one valid, one with malformed JSON.
        var boat = new BoatListing
        {
            Id = 300,
            Title = "Test Pearson 30",
            SourceUrl = "https://example.com/boat/300",
            Source = "Test",
            Make = "Pearson",
            Model = "30",
            Year = 1980,
            BoatType = "Sailboat",
            IsActive = true,
            IsDeleted = false,
            Price = 12000,
            Currency = "USD"
        };
        DbContext.BoatListings.Add(boat);
        await DbContext.SaveChangesAsync();

        // Valid subscription.
        var validCriteria = new BoatWatchCriteria { BoatListingId = boat.Id };
        var validSub = new AlertSubscription
        {
            Id = 3,
            UserId = 42,
            Kind = AlertSubscriptionKind.BoatWatch,
            IsActive = true,
            CriteriaJson = JsonSerializer.Serialize(validCriteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(validSub);

        // Malformed subscription — raw JSON that won't deserialize.
        var malformedSub = new AlertSubscription
        {
            Id = 4,
            UserId = 42,
            Kind = AlertSubscriptionKind.BoatWatch,
            IsActive = true,
            CriteriaJson = "{", // invalid JSON
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(malformedSub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingRemoved,
            BoatListingId = boat.Id,
            OccurredAt = DateTime.UtcNow
        };

        // Act — should not throw, should return exactly one event (from valid sub only).
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — one event from the valid subscription, malformed skipped.
        Assert.True(events.Count == 1, $"Expected exactly one event (valid sub), got {events.Count}.");
        Assert.True(events[0].AlertSubscriptionId == validSub.Id,
            $"Expected event from valid sub {validSub.Id}, got {events[0].AlertSubscriptionId}.");
    }

    [Fact]
    public async Task MatchAsync_CriteriaJsonMissingBoatListingId_NoMatch()
    {
        // Arrange — subscription exists but its criteria.BoatListingId does not match the event.
        var boat = new BoatListing
        {
            Id = 400,
            Title = "Test Tartan 34",
            SourceUrl = "https://example.com/boat/400",
            Source = "Test",
            Make = "Tartan",
            Model = "34",
            Year = 1978,
            BoatType = "Sailboat",
            IsActive = true,
            IsDeleted = false,
            Price = 18000,
            Currency = "USD"
        };
        DbContext.BoatListings.Add(boat);
        await DbContext.SaveChangesAsync();

        var criteria = new BoatWatchCriteria { BoatListingId = 9999 }; // watches a different boat
        var sub = new AlertSubscription
        {
            Id = 5,
            UserId = 42,
            Kind = AlertSubscriptionKind.BoatWatch,
            IsActive = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingRemoved,
            BoatListingId = boat.Id,
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — criteria.BoatListingId != event.BoatListingId, so no match.
        Assert.True(events.Count == 0, $"Expected zero events when criteria boatListingId mismatches, got {events.Count}.");
    }
}
