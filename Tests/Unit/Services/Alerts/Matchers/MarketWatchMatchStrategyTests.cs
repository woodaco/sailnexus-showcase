using System.Text.Json;
using Moq;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts;
using SailNexus.Services.Alerts.Matchers;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts.Matchers;

public class MarketWatchMatchStrategyTests : TestBase
{
    private readonly Mock<ILogger<MarketWatchMatchStrategy>> _logger = new();
    private readonly Mock<ISubscriptionEnforcementService> _enforcementService = new();
    private readonly MarketWatchMatchStrategy _sut;

    public MarketWatchMatchStrategyTests()
    {
        _enforcementService
            .Setup(s => s.CanUseAIFeaturesAsync(It.IsAny<int>()))
            .ReturnsAsync(true);
        _sut = new MarketWatchMatchStrategy(DbContext, _enforcementService.Object, _logger.Object);
    }

    [Fact]
    public async Task MatchAsync_NonMarketSegmentAggregatedEvent_ReturnsEmpty()
    {
        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.PriceChanged,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events for PriceChanged, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_NullSegmentKey_ReturnsEmpty()
    {
        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            BoatListingId = null,
            SegmentKey = null,
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events for null SegmentKey, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_SegmentMismatch_ReturnsEmpty()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 1,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Catalina|323|30-35|2010-2015|North America",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events for segment mismatch, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_ThresholdNotMet_ReturnsEmpty()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 2,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 2, ""inventoryChangePct"": 1}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events when threshold not met, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_PriceThresholdMet_ReturnsNotificationEvent()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 10m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 3,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 2}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 1, $"Expected exactly one notification event, got {events.Count}.");

        var evtObj = events[0];
        Assert.True(evtObj.Kind == AlertSubscriptionKind.MarketWatch, $"Expected Kind=MarketWatch, got {evtObj.Kind}.");
        Assert.True(evtObj.Severity == NotificationSeverity.Notable, $"Expected Severity=Notable, got {evtObj.Severity}.");
        Assert.True(evtObj.AlertSubscriptionId == sub.Id, $"Expected AlertSubscriptionId={sub.Id}, got {evtObj.AlertSubscriptionId}.");
        Assert.True(evtObj.TriggerEventType == CatalogEventType.MarketSegmentAggregated, $"Expected TriggerEventType=MarketSegmentAggregated, got {evtObj.TriggerEventType}.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Title), "Title should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Body), "Body should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.PayloadJson), "PayloadJson should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.DedupKey), "DedupKey should not be empty.");
        Assert.True(evtObj.PayloadJson.Contains("medianPriceChangePct"), "Payload should include medianPriceChangePct.");
    }

    [Fact]
    public async Task MatchAsync_InventoryThresholdMet_ReturnsNotificationEvent()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 10m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 4,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 2, ""inventoryChangePct"": 20}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 1, $"Expected exactly one notification event, got {events.Count}.");

        var evtObj = events[0];
        Assert.True(evtObj.Kind == AlertSubscriptionKind.MarketWatch, $"Expected Kind=MarketWatch, got {evtObj.Kind}.");
        Assert.True(evtObj.Severity == NotificationSeverity.Info, $"Expected Severity=Info (20% < 40% notable threshold), got {evtObj.Severity}.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Title), "Title should not be empty.");
        Assert.True(!string.IsNullOrEmpty(evtObj.Body), "Body should not be empty.");
        Assert.True(evtObj.PayloadJson.Contains("inventoryChangePct"), "Payload should include inventoryChangePct.");
    }

    [Fact]
    public async Task MatchAsync_BothThresholdsMet_ReturnsSingleNotificationEvent()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 5,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 15}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 1, $"Expected exactly one notification event, got {events.Count}.");

        var evtObj = events[0];
        Assert.True(evtObj.Kind == AlertSubscriptionKind.MarketWatch, $"Expected Kind=MarketWatch, got {evtObj.Kind}.");
        Assert.True(evtObj.Severity == NotificationSeverity.Notable, $"Expected Severity=Notable, got {evtObj.Severity}.");
        Assert.True(evtObj.PayloadJson.Contains("medianPriceChangePct"), "Payload should include medianPriceChangePct.");
        Assert.True(evtObj.PayloadJson.Contains("inventoryChangePct"), "Payload should include inventoryChangePct.");
    }

    [Fact]
    public async Task MatchAsync_PausedSubscription_Excluded()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 6,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            PausedUntil = DateTime.UtcNow.AddHours(24),
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events for paused subscription, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_MalformedCriteriaJson_SkippedWithoutThrowing()
    {
        var validCriteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var validSub = new AlertSubscription
        {
            Id = 7,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(validCriteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(validSub);

        var malformedSub = new AlertSubscription
        {
            Id = 8,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = "{",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(malformedSub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 1, $"Expected exactly one event (valid sub), got {events.Count}.");
        Assert.True(events[0].AlertSubscriptionId == validSub.Id, $"Expected event from valid sub {validSub.Id}, got {events[0].AlertSubscriptionId}.");
    }

    [Fact]
    public async Task MatchAsync_MalformedPayloadJson_SkippedWithoutThrowing()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 9,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = "{ broken json",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 0, $"Expected zero events for malformed payload, got {events.Count}.");
    }

    [Fact]
    public async Task MatchAsync_DedupKeyIsUniquePerEventAndSubscription()
    {
        var criteria1 = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var criteria2 = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 3m,
            InventoryMovementThresholdPct = 3m,
            AggregationWindow = "30d"
        };
        var sub1 = new AlertSubscription
        {
            Id = 10,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria1, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var sub2 = new AlertSubscription
        {
            Id = 11,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria2, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub1);
        DbContext.AlertSubscriptions.Add(sub2);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 2, $"Expected exactly two notification events, got {events.Count}.");
        Assert.True(events[0].DedupKey != events[1].DedupKey, "Dedup keys should be unique per subscription.");
    }

    [Fact]
    public async Task MatchAsync_ActionUrlFormat_Correct()
    {
        var criteria = new MarketWatchCriteria
        {
            Target = new SegmentMarketTarget { SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe" },
            PriceMovementThresholdPct = 5m,
            InventoryMovementThresholdPct = 5m,
            AggregationWindow = "30d"
        };
        var sub = new AlertSubscription
        {
            Id = 12,
            UserId = 42,
            Kind = AlertSubscriptionKind.MarketWatch,
            IsActive = true,
            RequiresProTier = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = "Beneteau|Oceanis 44|40-45|2015-2020|Europe",
            PayloadJson = @"{""medianPriceChangePct"": 10, ""inventoryChangePct"": 0}",
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        Assert.True(events.Count == 1, $"Expected exactly one notification event, got {events.Count}.");
        var evtObj = events[0];
        Assert.True(evtObj.PayloadJson.Contains("/app/market"), "ActionUrl should contain /app/market.");
    }
}
