using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Alerts;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <see cref="AlertSubscription"/> rows into alert-creation events
/// for the user's Journey timeline. Distinguishes between basic
/// <see cref="JourneyEventType.PriceAlertCreated"/> entries (BoatWatch /
/// SavedSearchWatch) and <see cref="JourneyEventType.SmartAlertCreated"/>
/// entries (Pro kinds: SimilarBoatWatch / DealWatch / MarketWatch).
///
/// Alert *fires* (triggered events) come from the <c>NotificationEvent</c>
/// stream via a separate collector.
/// </summary>
public class PriceAlertCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public PriceAlertCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.PriceAlertCreated,
        JourneyEventType.SmartAlertCreated,
    };

    public async Task<IReadOnlyList<JourneyEvent>> CollectAsync(
        int userId,
        string aspNetUserId,
        DateTime? since,
        DateTime? until,
        int limit,
        JourneyCollectorFilter filter,
        CancellationToken ct)
    {
        // Alert-creation events have no per-listing thread key — they cover an
        // arbitrary criteria set. Exclude under any boat/thread filter.
        if (filter.HasAny)
        {
            return Array.Empty<JourneyEvent>();
        }

        var query = _context.AlertSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId);

        if (since.HasValue)
        {
            query = query.Where(s => s.CreatedAt >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(s => s.CreatedAt < until.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var isSmart = row.Kind == AlertSubscriptionKind.SimilarBoatWatch
                       || row.Kind == AlertSubscriptionKind.DealWatch
                       || row.Kind == AlertSubscriptionKind.MarketWatch;

            var evt = new JourneyEvent
            {
                Id = $"alert:{row.Id}",
                Type = isSmart ? JourneyEventType.SmartAlertCreated : JourneyEventType.PriceAlertCreated,
                Timestamp = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),
                Title = BuildTitle(row.Name, row.Kind, isSmart),
                Subtitle = BuildSubtitle(row.Kind),
                ActionUrl = "/app/alerts",
                Metadata =
                {
                    ["kind"] = (byte)row.Kind,
                    ["isActive"] = row.IsActive,
                    ["matchCount"] = row.MatchCount,
                },
            };
            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }

    private static string BuildTitle(string? subName, AlertSubscriptionKind kind, bool isSmart)
    {
        var prefix = isSmart ? "Smart watch set" : "Lookout posted";
        if (!string.IsNullOrWhiteSpace(subName))
        {
            return $"{prefix}: {subName}";
        }
        return $"{prefix} ({kind})";
    }

    private static string? BuildSubtitle(AlertSubscriptionKind kind) => kind switch
    {
        AlertSubscriptionKind.BoatWatch => "Watching a specific boat",
        AlertSubscriptionKind.SavedSearchWatch => "Watching a saved search",
        AlertSubscriptionKind.SimilarBoatWatch => "Finding similar boats",
        AlertSubscriptionKind.DealWatch => "Hunting for deals",
        AlertSubscriptionKind.MarketWatch => "Tracking market segment",
        _ => null
    };
}
