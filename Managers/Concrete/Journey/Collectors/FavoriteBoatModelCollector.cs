using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>UserFavoriteBoats</c> rows into
/// <see cref="JourneyEventType.BoatModelFavorited"/> events. Distinct from
/// <c>FavoriteCollector</c>, which tracks favorited listings — this one tracks
/// favorited boat *classes/models* (e.g. "Hunter 36" rather than a specific hull).
/// No geo coordinates because a class is not a place.
/// </summary>
public class FavoriteBoatModelCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public FavoriteBoatModelCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.BoatModelFavorited,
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
        // Boat-MODEL favorites are anchored to a class (Make/Model), not a
        // specific listing. They carry no ThreadKey — exclude under any filter.
        if (filter.HasAny)
        {
            return Array.Empty<JourneyEvent>();
        }

        var query = _context.UserFavoriteBoats
            .AsNoTracking()
            .Where(f => f.UserId == userId);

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
            .Select(f => new
            {
                f.Id,
                f.CreatedDate,
                f.BoatId,
                f.Notes,
                BoatMake = f.Boat != null ? f.Boat.Make : null,
                BoatModel = f.Boat != null ? f.Boat.Model : null,
                BoatBuilder = f.Boat != null ? f.Boat.Builder : null,
            })
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var className = BuildClassName(row.BoatMake, row.BoatModel);
            var title = className is { Length: > 0 }
                ? $"Studied the {className} class"
                : "Studied a boat class";

            var evt = new JourneyEvent
            {
                Id = $"favoriteboat:{row.Id}",
                Type = JourneyEventType.BoatModelFavorited,
                Timestamp = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc),
                Title = title,
                Subtitle = row.BoatBuilder,
                Description = string.IsNullOrWhiteSpace(row.Notes) ? null : row.Notes,
                ActionUrl = $"/app/boats/{row.BoatId}",
            };
            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }

    private static string? BuildClassName(string? make, string? model)
    {
        var parts = new[] { make, model }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToArray();
        return parts.Length == 0 ? null : string.Join(' ', parts);
    }
}
