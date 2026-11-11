using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// Shared helpers used across all <see cref="IAlertMatchStrategy"/>
/// implementations. All methods are pure / static — no I/O.
/// </summary>
internal static class MatcherHelpers
{
    /// <summary>
    /// Deduplication key: <c>SHA-256(SubscriptionId|CatalogDomainEventId|BoatListingId)</c>.
    /// The NotificationEvents table has a unique index on
    /// <c>(AlertSubscriptionId, DedupKey)</c> so re-processing the same event
    /// hits the constraint and is silently skipped.
    /// </summary>
    public static string ComputeDedupKey(int subscriptionId, long catalogDomainEventId, int? boatListingId)
    {
        var input = $"{subscriptionId}|{catalogDomainEventId}|{boatListingId?.ToString() ?? "null"}";
        return SailNexus.Infrastructure.CryptoUtility.ComputeSha256(input).ToUpperInvariant();
    }

    public static string BuildBoatPayload(BoatListing boat, IDictionary<string, object?> extra)
    {
        // Prefer locally-stored image path, fall back to source URL, then to any image.
        var primary = boat.Images?.FirstOrDefault(i => i.IsPrimary) ?? boat.Images?.FirstOrDefault();
        var imageUrl = primary?.StoragePath ?? primary?.Url;

        var location = new[] { boat.City, boat.State, boat.Country }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        var payload = new Dictionary<string, object?>
        {
            ["boat"] = new Dictionary<string, object?>
            {
                ["id"] = boat.Id,
                ["title"] = boat.Title,
                ["price"] = boat.Price,
                ["currency"] = boat.Currency,
                ["year"] = boat.Year,
                ["make"] = boat.Make,
                ["model"] = boat.Model,
                ["length"] = boat.LengthOverall,
                ["location"] = location.Length > 0 ? string.Join(", ", location) : null,
                ["imageUrl"] = imageUrl,
                ["dealScore"] = boat.DealScore,
                ["marketPosition"] = boat.MarketPosition?.ToString()
            },
            ["actionUrl"] = $"/app/boat-listings/{boat.Id}"
        };

        foreach (var (k, v) in extra) payload[k] = v;

        return JsonSerializer.Serialize(payload);
    }

    public static NotificationEvent BuildNotificationEvent(
        AlertSubscription subscription,
        CatalogDomainEvent catalogEvent,
        NotificationSeverity severity,
        string title,
        string body,
        string payloadJson,
        int? primaryBoatId,
        int matchCount = 1,
        decimal? matchScore = null,
        List<int>? matchedBoatIds = null)
    {
        return new NotificationEvent
        {
            UserId = subscription.UserId,
            AlertSubscriptionId = subscription.Id,
            Kind = subscription.Kind,
            Severity = severity,
            TriggerEventType = catalogEvent.EventType,
            CatalogDomainEventId = catalogEvent.Id,
            PrimaryBoatListingId = primaryBoatId,
            MatchCount = matchCount,
            MatchScore = matchScore,
            MatchedBoatIdsJson = matchedBoatIds is { Count: > 0 }
                ? JsonSerializer.Serialize(matchedBoatIds)
                : null,
            Title = Truncate(title, 200),
            Body = Truncate(body, 2000),
            PayloadJson = payloadJson,
            CreatedAt = DateTime.UtcNow,
            DedupKey = ComputeDedupKey(subscription.Id, catalogEvent.Id, primaryBoatId)
        };
    }

    private static string Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty
        : value.Length <= max ? value
        : value[..(max - 1)] + "…";
}
