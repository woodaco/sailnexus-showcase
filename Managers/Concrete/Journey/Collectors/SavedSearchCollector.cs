using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>SavedSearches</c> rows into
/// <see cref="JourneyEventType.SearchSaved"/> events. The search has no
/// inherent geo location, so the events appear on the logbook but never on
/// the globe as waypoints — a deliberate choice to keep the map focused on
/// physical-place events.
/// </summary>
public class SavedSearchCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public SavedSearchCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.SearchSaved,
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
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithSearchThread(filter))
        {
            return Array.Empty<JourneyEvent>();
        }
        var targetSearchId = JourneyCollectorFilterHelpers.ResolveSavedSearchId(filter);

        var query = _context.SavedSearches
            .AsNoTracking()
            .Where(s => s.UserId == userId);

        if (targetSearchId.HasValue)
        {
            query = query.Where(s => s.Id == targetSearchId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(s => s.CreatedDate >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(s => s.CreatedDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.CreatedDate)
            .Take(limit)
            .Select(s => new
            {
                s.Id,
                s.CreatedDate,
                s.Name,
                s.ResultCount,
            })
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var evt = new JourneyEvent
            {
                Id = $"savedsearch:{row.Id}",
                Type = JourneyEventType.SearchSaved,
                Timestamp = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc),
                Title = string.IsNullOrWhiteSpace(row.Name)
                    ? "Standing orders posted"
                    : $"Standing orders: {row.Name}",
                Subtitle = row.ResultCount > 0
                    ? $"{row.ResultCount} matching vessels at the time"
                    : null,
                Search = new JourneySearchContext
                {
                    SavedSearchId = row.Id,
                    Name = row.Name,
                    LastResultCount = row.ResultCount,
                },
                ThreadKey = $"search:{row.Id}",
                ActionUrl = $"/app/boat-listings?searchId={row.Id}",
            };
            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }
}
