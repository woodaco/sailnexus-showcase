using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>UserFavorites</c> rows into <see cref="JourneyEventType.BoatFavorited"/>
/// events PLUS <see cref="JourneyEventType.InterestStatusChanged"/> events when a
/// favorite's <see cref="UserFavorite.Status"/> has been updated since the user
/// first dropped anchor. These are the strongest "interest" signals on the
/// timeline and anchor the user's shortlist.
/// </summary>
public class FavoriteCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public FavoriteCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.BoatFavorited,
        JourneyEventType.InterestStatusChanged,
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

        var query = _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId);

        if (targetBoatId.HasValue)
        {
            query = query.Where(f => f.BoatListingId == targetBoatId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(f => f.CreatedDate >= since.Value);
        }

        if (until.HasValue)
        {
            query = query.Where(f => f.CreatedDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(f => f.CreatedDate)
            .Take(limit)
            .Include(f => f.BoatListing!)
                .ThenInclude(l => l.Marina)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var boat = JourneyContextFactory.BoatContextFrom(row.BoatListing);
            var location = JourneyContextFactory.LocationFrom(row.BoatListing);

            var evt = new JourneyEvent
            {
                Id = $"favorite:{row.Id}",
                Type = JourneyEventType.BoatFavorited,
                Timestamp = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc),
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Dropped Anchor on {t}"
                    : "Dropped Anchor",
                Subtitle = BuildSubtitle(boat, location),
                Description = string.IsNullOrWhiteSpace(row.Notes) ? null : row.Notes,
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
            };

            JourneyEventMetadata.Apply(evt);
            events.Add(evt);

            // If the user has promoted/demoted this favorite to a non-default
            // status AND the status change happened AFTER the initial favorite
            // (i.e., it's a real transition, not just the default-set-on-create),
            // emit a separate InterestStatusChanged event pinned to the change
            // timestamp. This gives the voyage a first-class "I got serious about
            // this boat" moment rather than burying it in sub-badges.
            if (row.Status != InterestStatus.Watching
                && row.StatusChangedAt > row.CreatedDate.AddMinutes(1))
            {
                if (since.HasValue && row.StatusChangedAt < since.Value) continue;
                if (until.HasValue && row.StatusChangedAt >= until.Value) continue;

                var statusEvt = new JourneyEvent
                {
                    Id = $"favorite-status:{row.Id}:{(int)row.Status}",
                    Type = JourneyEventType.InterestStatusChanged,
                    Timestamp = DateTime.SpecifyKind(row.StatusChangedAt, DateTimeKind.Utc),
                    Title = boat?.Title is { Length: > 0 } st
                        ? $"Marked {st} as {row.Status}"
                        : $"Interest updated → {row.Status}",
                    Subtitle = row.Status switch
                    {
                        InterestStatus.Pursuing => "Actively tracking this one",
                        InterestStatus.Passed => "Ruled out — archived",
                        InterestStatus.Dream => "Added to the dream list",
                        _ => "Back to watching",
                    },
                    Boat = boat,
                    Location = location,
                    ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                    ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                    Metadata = new Dictionary<string, object?>
                    {
                        ["newStatus"] = row.Status.ToString(),
                        ["status"] = (int)row.Status,
                    },
                };
                JourneyEventMetadata.Apply(statusEvt);
                events.Add(statusEvt);
            }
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
            var symbol = boat.Currency switch { "EUR" => "€", "GBP" => "£", _ => "$" };
            parts.Add($"Asking {symbol}{boat.Price.Value:N0}");
        }
        if (loc?.DisplayName is { Length: > 0 } name)
        {
            parts.Add(name);
        }
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }
}
