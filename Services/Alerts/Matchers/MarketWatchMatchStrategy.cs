using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;
using SailNexus.Services.Users;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// MarketWatch strategy — processes <see cref="CatalogEventType.MarketSegmentAggregated"/>
/// events produced by <c>MarketTrendAggregationJob</c>. Each event carries
/// aggregate deltas for a named segment (cluster or segment key); the strategy
/// matches it against subscriptions targeting that segment and fires if any
/// configured threshold is crossed.
///
/// Pro-gated (new-in-V2 Kind — no legacy backfill).
/// </summary>
public sealed class MarketWatchMatchStrategy : IAlertMatchStrategy
{
    private const decimal NotablePriceMovePct = 10m;
    private const decimal NotableInventoryMovePct = 40m;
    private const string MarketActionUrl = "/app/market";
    private const string AuditChangeTypeAutoDeactivated = "auto_deactivated";
    private const string AuditReasonProLapsed = "pro_subscription_lapsed";

    private const string PropMedianPriceChangePct = "medianPriceChangePct";
    private const string PropInventoryChangePct = "inventoryChangePct";
    private const string PropWindowDays = "windowDays";

    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<MarketWatchMatchStrategy> _logger;

    public MarketWatchMatchStrategy(
        SailboatNexusContext context,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<MarketWatchMatchStrategy> logger)
    {
        _context = context;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.MarketWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        if (evt.EventType != CatalogEventType.MarketSegmentAggregated)
            return [];

        using var doc = SafeParse(evt.PayloadJson);
        if (doc is null) return [];

        // Payload contract (produced by MarketTrendAggregationJob):
        //   { segmentKey, windowDays, periodLabel, medianPriceChangePct,
        //     inventoryChangePct, listingCount, medianPrice }
        var medianPct = GetDecimal(doc, PropMedianPriceChangePct) ?? 0m;
        var inventoryPct = GetDecimal(doc, PropInventoryChangePct) ?? 0m;
        var eventWindowDays = GetInt(doc, PropWindowDays) ?? 0;

        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.MarketWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .ToListAsync(cancellationToken);
        if (candidateSubs.Count == 0) return [];

        var result = new List<NotificationEvent>();
        foreach (var sub in candidateSubs)
        {
            var canUseAI = await _subscriptionEnforcement.CanUseAIFeaturesAsync(sub.UserId);
            if (!canUseAI)
            {
                await AutoDeactivatePro(sub, cancellationToken);
                continue;
            }

            var criteria = CriteriaSerializer.DeserializeMarketWatch(sub.CriteriaJson);
            if (criteria is null || criteria.Target is null)
            {
                _logger.LogWarning("MarketWatch {SubId} has malformed CriteriaJson", sub.Id);
                continue;
            }

            if (!TargetMatches(criteria.Target, evt)) continue;

            // Window match — only consider events for the window the subscriber configured.
            var subWindowDays = ParseWindowDays(criteria.AggregationWindow);
            if (eventWindowDays > 0 && subWindowDays > 0 && eventWindowDays != subWindowDays) continue;

            var crossedPrice = Math.Abs(medianPct) >= criteria.PriceMovementThresholdPct;
            var crossedInventory = Math.Abs(inventoryPct) >= criteria.InventoryMovementThresholdPct;
            if (!crossedPrice && !crossedInventory) continue;

            var severity = (Math.Abs(medianPct) >= NotablePriceMovePct || Math.Abs(inventoryPct) >= NotableInventoryMovePct)
                ? NotificationSeverity.Notable
                : NotificationSeverity.Info;

            var targetLabel = DescribeTarget(criteria.Target);
            var title = $"Market update: {targetLabel}";
            var body = BuildBody(medianPct, inventoryPct, criteria, crossedPrice, crossedInventory);

            var payload = JsonSerializer.Serialize(new
            {
                target = targetLabel,
                medianPriceChangePct = medianPct,
                inventoryChangePct = inventoryPct,
                priceThreshold = criteria.PriceMovementThresholdPct,
                inventoryThreshold = criteria.InventoryMovementThresholdPct,
                actionUrl = MarketActionUrl
            });

            result.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: severity,
                title: title,
                body: body,
                payloadJson: payload,
                primaryBoatId: null));
        }

        return result;
    }

    private static bool TargetMatches(MarketTarget target, CatalogDomainEvent evt)
    {
        return target switch
        {
            SegmentMarketTarget s => !string.IsNullOrEmpty(evt.SegmentKey)
                && string.Equals(evt.SegmentKey, s.SegmentKey, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static string DescribeTarget(MarketTarget target) => target switch
    {
        SegmentMarketTarget s => s.SegmentKey,
        _ => "market segment"
    };

    private static int ParseWindowDays(string? window)
    {
        if (string.IsNullOrWhiteSpace(window)) return 0;
        var trimmed = window.Trim().TrimEnd('d', 'D');
        return int.TryParse(trimmed, out var days) && days > 0 ? days : 0;
    }

    private static string BuildBody(
        decimal medianPct,
        decimal inventoryPct,
        MarketWatchCriteria criteria,
        bool crossedPrice,
        bool crossedInventory)
    {
        var pieces = new List<string>();
        if (crossedPrice)
        {
            var direction = medianPct >= 0 ? "rose" : "fell";
            pieces.Add($"median price {direction} {Math.Abs(medianPct):0.#}% over {criteria.AggregationWindow}");
        }
        if (crossedInventory)
        {
            var direction = inventoryPct >= 0 ? "grew" : "shrank";
            pieces.Add($"inventory {direction} by {Math.Abs(inventoryPct):0.#}%");
        }
        return pieces.Count > 0
            ? $"Your market watch triggered: {string.Join("; ", pieces)}."
            : "Your market watch triggered.";
    }

    /// <summary>
    /// Stage an auto-deactivation on the tracked subscription + insert an audit
    /// row. The matcher host commits at the end of the batch — do NOT
    /// SaveChangesAsync here (mid-loop commits break idempotency).
    /// </summary>
    private Task AutoDeactivatePro(AlertSubscription sub, CancellationToken cancellationToken)
    {
        sub.IsActive = false;
        sub.UpdatedAt = DateTime.UtcNow;
        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangeType = AuditChangeTypeAutoDeactivated,
            Reason = AuditReasonProLapsed
        });
        _logger.LogInformation("Auto-deactivated MarketWatch {SubId} (user {UserId}, pro lapsed)", sub.Id, sub.UserId);
        return Task.CompletedTask;
    }

    private static JsonDocument? SafeParse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }

    private static decimal? GetDecimal(JsonDocument? doc, string property)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(property, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.Number) return null;
        return prop.TryGetDecimal(out var v) ? v : null;
    }

    private static int? GetInt(JsonDocument? doc, string property)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(property, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.Number) return null;
        return prop.TryGetInt32(out var v) ? v : null;
    }
}
