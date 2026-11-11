using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Users;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// DealWatch strategy — fires when a listing's deal score crosses a user's
/// threshold (rising edge) or when a newly-created listing is already above
/// threshold at arrival. Pro-gated.
/// </summary>
public sealed class DealWatchMatchStrategy : IAlertMatchStrategy
{
    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<DealWatchMatchStrategy> _logger;

    public DealWatchMatchStrategy(
        SailboatNexusContext context,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<DealWatchMatchStrategy> logger)
    {
        _context = context;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.DealWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        if (!evt.BoatListingId.HasValue) return Array.Empty<NotificationEvent>();
        if (evt.EventType != CatalogEventType.DealScoreChanged
            && evt.EventType != CatalogEventType.ListingCreated)
            return Array.Empty<NotificationEvent>();

        var boatId = evt.BoatListingId.Value;
        var boat = await _context.BoatListings
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId && b.IsActive && !b.IsDeleted, cancellationToken);
        if (boat is null) return Array.Empty<NotificationEvent>();

        // Extract old/new scores for rising-edge detection on DealScoreChanged events.
        decimal? oldScore = null;
        decimal? newScore = boat.DealScore;
        if (evt.EventType == CatalogEventType.DealScoreChanged)
        {
            using var doc = SafeParse(evt.PayloadJson);
            oldScore = GetDecimal(doc, "from");
            newScore = GetDecimal(doc, "to") ?? newScore;
        }

        // No score → no deal watch match.
        if (!newScore.HasValue) return Array.Empty<NotificationEvent>();

        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.DealWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .ToListAsync(cancellationToken);

        var result = new List<NotificationEvent>();
        foreach (var sub in candidateSubs)
        {
            // Pro gate
            var canUseAI = await _subscriptionEnforcement.CanUseAIFeaturesAsync(sub.UserId);
            if (!canUseAI)
            {
                await AutoDeactivatePro(sub, cancellationToken);
                continue;
            }

            var criteria = CriteriaSerializer.DeserializeDealWatch(sub.CriteriaJson);
            if (criteria is null)
            {
                _logger.LogWarning("DealWatch {SubId} has malformed CriteriaJson", sub.Id);
                continue;
            }

            // Threshold gate
            if (newScore.Value < criteria.MinDealScore) continue;

            // Rising-edge gate: for DealScoreChanged events, skip unless the
            // score CROSSED the threshold this time (was below, now at/above).
            if (evt.EventType == CatalogEventType.DealScoreChanged
                && oldScore.HasValue
                && oldScore.Value >= criteria.MinDealScore)
                continue;

            // Condition score filter
            if (criteria.MinConditionScore.HasValue
                && (!boat.ConditionScore.HasValue || boat.ConditionScore.Value < criteria.MinConditionScore.Value))
                continue;

            // Market position filter (any / undervalued / fair)
            if (!string.IsNullOrWhiteSpace(criteria.MarketPosition)
                && !string.Equals(criteria.MarketPosition, "any", StringComparison.OrdinalIgnoreCase))
            {
                var boatPos = boat.MarketPosition?.ToString();
                if (!string.Equals(boatPos, criteria.MarketPosition, StringComparison.OrdinalIgnoreCase))
                    continue;
            }

            // Scope filters — all AND together
            if (!PassesScopeFilters(criteria, boat)) continue;

            var severity = newScore.Value >= 90m
                ? NotificationSeverity.Urgent
                : NotificationSeverity.Notable;

            var title = $"Deal alert: {boat.Title} scored {newScore.Value:N0}";
            var body = oldScore.HasValue
                ? $"Deal score rose from {oldScore.Value:N0} to {newScore.Value:N0} (your threshold: {criteria.MinDealScore:N0})."
                : $"New listing with deal score {newScore.Value:N0} (your threshold: {criteria.MinDealScore:N0}).";

            var payload = MatcherHelpers.BuildBoatPayload(boat, new Dictionary<string, object?>
            {
                ["dealScore"] = newScore,
                ["previousDealScore"] = oldScore,
                ["threshold"] = criteria.MinDealScore,
                ["marketPosition"] = boat.MarketPosition?.ToString()
            });

            result.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: severity,
                title: title,
                body: body,
                payloadJson: payload,
                primaryBoatId: boat.Id,
                matchScore: newScore));
        }

        return result;
    }

    private static bool PassesScopeFilters(DealWatchCriteria criteria, BoatListing boat)
    {
        if (criteria.BoatTypes is { Count: > 0 }
            && !criteria.BoatTypes.Contains(boat.BoatType ?? "", StringComparer.OrdinalIgnoreCase))
            return false;
        if (criteria.MinPrice.HasValue && boat.Price < criteria.MinPrice.Value) return false;
        if (criteria.MaxPrice.HasValue && boat.Price > criteria.MaxPrice.Value) return false;
        if (criteria.MinLength.HasValue && (!boat.LengthOverall.HasValue || boat.LengthOverall.Value < criteria.MinLength.Value)) return false;
        if (criteria.MaxLength.HasValue && (!boat.LengthOverall.HasValue || boat.LengthOverall.Value > criteria.MaxLength.Value)) return false;
        if (criteria.Locations is { Count: > 0 })
        {
            var locationCandidates = new[] { boat.Country, boat.State, boat.City }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToArray();
            if (!criteria.Locations.Any(loc => locationCandidates.Any(c =>
                    c!.Contains(loc, StringComparison.OrdinalIgnoreCase))))
                return false;
        }
        return true;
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
            ChangeType = "auto_deactivated",
            Reason = "pro_subscription_lapsed"
        });
        _logger.LogInformation("Auto-deactivated DealWatch {SubId} (user {UserId}, pro lapsed)", sub.Id, sub.UserId);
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
}
