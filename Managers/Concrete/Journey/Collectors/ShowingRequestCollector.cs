using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>ShowingRequests</c> into up to two events per row:
///  1. Always: a <see cref="JourneyEventType.ShowingRequested"/> event at RequestDate.
///  2. Conditionally based on Status:
///  Confirmed → <see cref="JourneyEventType.ShowingConfirmed"/> at ConfirmedDate
///  Completed → <see cref="JourneyEventType.ShowingCompleted"/> at ConfirmedDate
///  (fallback to RequestDate when ConfirmedDate is null)
///  Cancelled → <see cref="JourneyEventType.ShowingCancelled"/> at ConfirmedDate
///  (fallback to RequestDate)
/// </summary>
public class ShowingRequestCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public ShowingRequestCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.ShowingRequested,
        JourneyEventType.ShowingConfirmed,
        JourneyEventType.ShowingCompleted,
        JourneyEventType.ShowingCancelled,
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
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithBoatThread(filter))
        {
            return Array.Empty<JourneyEvent>();
        }
        var targetBoatId = JourneyCollectorFilterHelpers.ResolveBoatListingId(filter);

        var query = _context.ShowingRequests
            .AsNoTracking()
            .Where(s => s.UserId == userId);

        if (targetBoatId.HasValue)
        {
            query = query.Where(s => s.BoatListingId == targetBoatId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(s => s.RequestDate >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(s => s.RequestDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.RequestDate)
            .Take(limit)
            .Include(s => s.BoatListing!)
                .ThenInclude(l => l.Marina)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count * 2);
        foreach (var row in rows)
        {
            var boat = JourneyContextFactory.BoatContextFrom(row.BoatListing);
            var location = JourneyContextFactory.LocationFrom(row.BoatListing);

            events.Add(BuildEvent(
                $"showing:{row.Id}",
                JourneyEventType.ShowingRequested,
                DateTime.SpecifyKind(row.RequestDate, DateTimeKind.Utc),
                boat?.Title is { Length: > 0 } t ? $"Boarding party requested: {t}" : "Boarding party requested",
                FormatShowingSubtitle(row.PreferredDate1, row.PreferredTimeSlot),
                row.Status,
                boat, location));

            if (row.ConfirmedDate.HasValue)
            {
                var secondaryType = row.Status switch
                {
                    "Confirmed" => JourneyEventType.ShowingConfirmed,
                    "Completed" => JourneyEventType.ShowingCompleted,
                    "Cancelled" => JourneyEventType.ShowingCancelled,
                    _ => (JourneyEventType?)null,
                };

                if (secondaryType is { } secondary)
                {
                    events.Add(BuildEvent(
                        $"showing-{row.Status.ToLowerInvariant()}:{row.Id}",
                        secondary,
                        DateTime.SpecifyKind(row.ConfirmedDate.Value, DateTimeKind.Utc),
                        BuildSecondaryTitle(secondary, boat?.Title),
                        null,
                        row.Status,
                        boat, location));
                }
            }
        }

        return events;
    }

    private static JourneyEvent BuildEvent(
        string id,
        JourneyEventType type,
        DateTime timestamp,
        string title,
        string? subtitle,
        string status,
        JourneyBoatContext? boat,
        JourneyEventLocation? location)
    {
        var evt = new JourneyEvent
        {
            Id = id,
            Type = type,
            Timestamp = timestamp,
            Title = title,
            Subtitle = subtitle,
            Boat = boat,
            Location = location,
            ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
            ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
            Metadata =
            {
                [JourneyEventMetadataKeys.Status] = status,
            },
        };
        JourneyEventMetadata.Apply(evt);
        return evt;
    }

    private static string BuildSecondaryTitle(JourneyEventType type, string? boatTitle) => type switch
    {
        JourneyEventType.ShowingConfirmed => boatTitle is { Length: > 0 }
            ? $"Showing confirmed for {boatTitle}"
            : "Showing confirmed",
        JourneyEventType.ShowingCompleted => boatTitle is { Length: > 0 }
            ? $"Stepped aboard {boatTitle}"
            : "Stepped aboard",
        JourneyEventType.ShowingCancelled => boatTitle is { Length: > 0 }
            ? $"Showing cancelled for {boatTitle}"
            : "Showing cancelled",
        _ => "Showing update",
    };

    private static string FormatShowingSubtitle(DateTime preferredDate, string? timeSlot)
    {
        var date = preferredDate.ToString("MMM d, yyyy");
        return string.IsNullOrWhiteSpace(timeSlot) ? date : $"{date} · {timeSlot}";
    }
}
