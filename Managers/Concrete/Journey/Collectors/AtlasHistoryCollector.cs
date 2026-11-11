using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects historical port docking and famous voyage exploration events
/// from the History Atlas user visit tables into journey events.
/// </summary>
public class AtlasHistoryCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasHistoryCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.HistoricalPortDocked,
        JourneyEventType.FamousVoyageExplored,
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
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithAtlasThread(
                filter, JourneyCollectorFilterHelpers.AtlasHistoryPrefix))
        {
            return Array.Empty<JourneyEvent>();
        }
        var slugFilter = string.IsNullOrEmpty(filter.ThreadKey)
            ? null
            : filter.ThreadKey[JourneyCollectorFilterHelpers.AtlasHistoryPrefix.Length..];

        var events = new List<JourneyEvent>();

        // Port dockings
        var portsQuery = _context.AtlasUserHistoricalPortVisits
            .AsNoTracking()
            .Include(v => v.HistoricalPort)
            .Where(v => v.UserId == userId);
        if (slugFilter is not null)
        {
            portsQuery = portsQuery.Where(v => v.HistoricalPort!.Slug == slugFilter);
        }
        var portVisits = await portsQuery
            .OrderByDescending(v => v.FirstVisitedAt)
            .Take(limit)
            .ToListAsync(ct);

        foreach (var visit in portVisits)
        {
            if (visit.HistoricalPort is null) continue;
            var port = visit.HistoricalPort;

            if (InRange(visit.FirstVisitedAt, since, until))
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-port-dock:{visit.Id}",
                    Type = JourneyEventType.HistoricalPortDocked,
                    Timestamp = DateTime.SpecifyKind(visit.FirstVisitedAt, DateTimeKind.Utc),
                    Title = $"Docked at {port.Name}",
                    Subtitle = port.Summary.Length > 80
                        ? port.Summary[..77] + "..."
                        : port.Summary,
                    ThreadKey = $"atlas-history:{port.Slug}",
                    ActionUrl = "/app/atlas/history",
                    Metadata = new Dictionary<string, object?>
                    {
                        ["portId"] = port.Id,
                        ["portSlug"] = port.Slug,
                    },
                };
                JourneyEventMetadata.Apply(e);
                events.Add(e);
            }
        }

        // Voyage explorations
        var voyageQuery = _context.AtlasUserFamousVoyageVisits
            .AsNoTracking()
            .Include(v => v.FamousVoyage)
            .Where(v => v.UserId == userId);
        if (slugFilter is not null)
        {
            voyageQuery = voyageQuery.Where(v => v.FamousVoyage!.Slug == slugFilter);
        }
        var voyageVisits = await voyageQuery
            .OrderByDescending(v => v.FirstExploredAt)
            .Take(limit)
            .ToListAsync(ct);

        foreach (var visit in voyageVisits)
        {
            if (visit.FamousVoyage is null) continue;
            var voyage = visit.FamousVoyage;

            if (InRange(visit.FirstExploredAt, since, until))
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-voyage-explore:{visit.Id}",
                    Type = JourneyEventType.FamousVoyageExplored,
                    Timestamp = DateTime.SpecifyKind(visit.FirstExploredAt, DateTimeKind.Utc),
                    Title = $"Explored: {voyage.Title}",
                    Subtitle = $"{voyage.PersonName} aboard {voyage.VesselName} ({voyage.StartYear}–{voyage.EndYear})",
                    ThreadKey = $"atlas-history:{voyage.Slug}",
                    ActionUrl = "/app/atlas/history",
                    Metadata = new Dictionary<string, object?>
                    {
                        ["voyageId"] = voyage.Id,
                        ["voyageSlug"] = voyage.Slug,
                    },
                };
                JourneyEventMetadata.Apply(e);
                events.Add(e);
            }
        }

        // Merge and limit
        return events
            .OrderByDescending(e => e.Timestamp)
            .Take(limit)
            .ToList();
    }

    private static bool InRange(DateTime when, DateTime? since, DateTime? until)
    {
        if (since.HasValue && when < since.Value) return false;
        if (until.HasValue && when >= until.Value) return false;
        return true;
    }
}
