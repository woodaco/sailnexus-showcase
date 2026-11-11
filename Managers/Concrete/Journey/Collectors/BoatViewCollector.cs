using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>UserBoatViews</c> rows into <see cref="JourneyEventType.BoatViewed"/>
/// events. One row per view, ordered newest first at the SQL level so the per-source
/// limit trims the oldest events rather than the newest.
/// </summary>
public class BoatViewCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public BoatViewCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.BoatViewed,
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
        // W8-1: this collector only emits boat-keyed events. If the caller asked
        // for a non-boat thread (e.g. "search:42", "atlas:..."), we can short-circuit.
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithBoatThread(filter))
        {
            return Array.Empty<JourneyEvent>();
        }
        var targetBoatId = JourneyCollectorFilterHelpers.ResolveBoatListingId(filter);

        var query = _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId);

        if (targetBoatId.HasValue)
        {
            query = query.Where(v => v.BoatListingId == targetBoatId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(v => v.ViewedAt >= since.Value);
        }

        if (until.HasValue)
        {
            query = query.Where(v => v.ViewedAt < until.Value);
        }

        var rows = await query
            .OrderByDescending(v => v.ViewedAt)
            .Take(limit)
            .Include(v => v.BoatListing!)
                .ThenInclude(l => l.Marina)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var boat = JourneyContextFactory.BoatContextFrom(row.BoatListing);
            var location = JourneyContextFactory.LocationFrom(row.BoatListing);

            var evt = new JourneyEvent
            {
                Id = $"view:{row.Id}",
                Type = JourneyEventType.BoatViewed,
                Timestamp = DateTime.SpecifyKind(row.ViewedAt, DateTimeKind.Utc),
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Sighted {t}"
                    : "Sighted a Vessel",
                Subtitle = BuildSubtitle(boat, location),
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
            };

            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }

    private static string? BuildSubtitle(JourneyBoatContext? boat, JourneyEventLocation? loc)
    {
        if (boat is null)
        {
            return null;
        }

        var parts = new List<string>();
        if (boat.Price is > 0)
        {
            parts.Add(FormatPrice(boat.Price.Value, boat.Currency));
        }
        if (loc?.DisplayName is { Length: > 0 } name)
        {
            parts.Add(name);
        }
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private static string FormatPrice(decimal price, string? currency)
    {
        var symbol = currency switch
        {
            "EUR" => "€",
            "GBP" => "£",
            _ => "$",
        };
        if (price >= 1_000_000m)
        {
            return $"{symbol}{price / 1_000_000m:0.##}M";
        }
        if (price >= 1_000m)
        {
            return $"{symbol}{price / 1_000m:0.#}K";
        }
        return $"{symbol}{price:0}";
    }
}
