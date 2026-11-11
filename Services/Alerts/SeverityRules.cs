using System.Text.Json;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Pure function that assigns <see cref="NotificationSeverity"/> to a generated
/// <see cref="NotificationEvent"/> based on the subscription kind, trigger
/// event type, and event payload. Called by the matcher at event creation time.
///
/// Severity drives:
///   - SMS gating (Urgent only)
///   - Push priority flag
///   - Quiet-hours override (Urgent bypasses quiet hours)
///   - Email subject decoration
///   - Inbox icon color
///
/// See plan harmonic-singing-reef Section 3.4 for the rules table.
/// </summary>
public static class SeverityRules
{
    // BoatWatch price-drop thresholds
    private const decimal PriceDropUrgentAbs = 10_000m;
    private const decimal PriceDropUrgentPct = 10m;
    private const decimal PriceDropNotablePct = 3m;

    // SimilarBoatWatch / DealWatch / MarketWatch thresholds
    private const decimal SimilarBoatNotableScore = 0.85m;
    private const decimal DealScoreUrgent = 90m;
    private const decimal MarketMoveLargeMedianPct = 10m;
    private const decimal MarketMoveLargeInventoryPct = 40m;

    /// <summary>
    /// Rule: BoatWatch price-drop severity based on absolute + percentage drop.
    /// Urgent at ≥ 10% or ≥ $10,000. Notable at ≥ 3%. Info otherwise.
    /// Opposite-direction price changes are always Info (not interesting to most users).
    /// </summary>
    public static NotificationSeverity ForBoatWatchPriceChange(decimal deltaAbs, decimal deltaPct)
    {
        if (deltaAbs >= 0) return NotificationSeverity.Info; // price went up or stayed
        var magnitudeAbs = -deltaAbs;
        var magnitudePct = -deltaPct;
        if (magnitudeAbs >= PriceDropUrgentAbs || magnitudePct >= PriceDropUrgentPct) return NotificationSeverity.Urgent;
        if (magnitudePct >= PriceDropNotablePct) return NotificationSeverity.Notable;
        return NotificationSeverity.Info;
    }

    /// <summary>
    /// Resolve severity given a subscription kind + trigger event type +
    /// event payload JSON. Defaults to <see cref="NotificationSeverity.Info"/>
    /// when no specific rule applies.
    /// </summary>
    public static NotificationSeverity Resolve(
        AlertSubscriptionKind kind,
        CatalogEventType triggerType,
        string payloadJson)
    {
        using var doc = TryParsePayload(payloadJson);
        return (kind, triggerType) switch
        {
            // BoatWatch rules
            (AlertSubscriptionKind.BoatWatch, CatalogEventType.PriceChanged) =>
                ForBoatWatchPriceChange(
                    GetDecimal(doc, "deltaAbs") ?? 0,
                    GetDecimal(doc, "deltaPct") ?? 0),
            (AlertSubscriptionKind.BoatWatch, CatalogEventType.ListingRemoved) => NotificationSeverity.Urgent,
            (AlertSubscriptionKind.BoatWatch, CatalogEventType.ListingReturned) => NotificationSeverity.Notable,
            (AlertSubscriptionKind.BoatWatch, CatalogEventType.SellerActivityDetected) => NotificationSeverity.Notable,
            (AlertSubscriptionKind.BoatWatch, CatalogEventType.ListingUpdated) => NotificationSeverity.Info,

            // SavedSearchWatch rules
            (AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.ListingCreated) => NotificationSeverity.Notable,
            (AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.ListingUpdated) => NotificationSeverity.Notable,
            (AlertSubscriptionKind.SavedSearchWatch, CatalogEventType.PriceChanged) => NotificationSeverity.Info,

            // SimilarBoatWatch rules — severity scales with similarity score.
            (AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.ListingCreated) =>
                (GetDecimal(doc, "similarityScore") ?? 0m) >= SimilarBoatNotableScore
                    ? NotificationSeverity.Notable
                    : NotificationSeverity.Info,
            (AlertSubscriptionKind.SimilarBoatWatch, CatalogEventType.ListingUpdated) =>
                NotificationSeverity.Info,

            // DealWatch rules — rising edge severity scales with deal score.
            (AlertSubscriptionKind.DealWatch, CatalogEventType.DealScoreChanged) =>
                (GetDecimal(doc, "to") ?? 0m) >= DealScoreUrgent
                    ? NotificationSeverity.Urgent
                    : NotificationSeverity.Notable,
            (AlertSubscriptionKind.DealWatch, CatalogEventType.ListingCreated) => NotificationSeverity.Notable,

            // MarketWatch rules — severity scales with movement magnitude.
            (AlertSubscriptionKind.MarketWatch, CatalogEventType.MarketSegmentAggregated) =>
                IsLargeMarketMove(doc) ? NotificationSeverity.Notable : NotificationSeverity.Info,

            _ => NotificationSeverity.Info
        };
    }

    private static JsonDocument? TryParsePayload(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }

    private static decimal? GetDecimal(JsonDocument? doc, string propertyName)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(propertyName, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.Number) return null;
        return prop.TryGetDecimal(out var v) ? v : null;
    }

    private static bool IsLargeMarketMove(JsonDocument? doc)
    {
        var medianPct = GetDecimal(doc, "medianPriceChangePct") ?? 0m;
        var inventoryPct = GetDecimal(doc, "inventoryChangePct") ?? 0m;
        return Math.Abs(medianPct) >= MarketMoveLargeMedianPct || Math.Abs(inventoryPct) >= MarketMoveLargeInventoryPct;
    }
}
