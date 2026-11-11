using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>SurveyRequests</c> rows into sea-trial events. Emits the initial
/// <see cref="JourneyEventType.SurveyRequested"/> always, plus a follow-up
/// <see cref="JourneyEventType.SurveyScheduled"/> or <see cref="JourneyEventType.SurveyCompleted"/>
/// event when the status reflects progress. Survey completion is the strongest
/// late-journey signal before purchase.
/// </summary>
public class SurveyRequestCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public SurveyRequestCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.SurveyRequested,
        JourneyEventType.SurveyScheduled,
        JourneyEventType.SurveyCompleted,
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

        var query = _context.SurveyRequests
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

            var requested = new JourneyEvent
            {
                Id = $"survey:{row.Id}",
                Type = JourneyEventType.SurveyRequested,
                Timestamp = DateTime.SpecifyKind(row.RequestDate, DateTimeKind.Utc),
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Sea trial requested for {t}"
                    : "Sea trial requested",
                Subtitle = $"{row.SurveyType} survey · starting {row.PreferredStartDate:MMM d, yyyy}",
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                Metadata =
                {
                    ["surveyType"] = row.SurveyType,
                    [JourneyEventMetadataKeys.Status] = row.Status,
                },
            };
            JourneyEventMetadata.Apply(requested);
            events.Add(requested);

            var followUpType = row.Status switch
            {
                "Scheduled" or "InProgress" => JourneyEventType.SurveyScheduled,
                "Completed" => JourneyEventType.SurveyCompleted,
                _ => (JourneyEventType?)null,
            };

            if (followUpType is { } follow)
            {
                // Use the real transition timestamp when we have one. When we
                // don't (rows captured before ScheduledDate/CompletedDate
                // were tracked), fall back to RequestDate — honest but
                // collapses the status events onto the request day.
                var realTs = follow switch
                {
                    JourneyEventType.SurveyCompleted => row.CompletedDate,
                    JourneyEventType.SurveyScheduled => row.ScheduledDate,
                    _ => (DateTime?)null,
                };
                var followTs = realTs ?? row.RequestDate;
                var followUp = new JourneyEvent
                {
                    Id = $"survey-{row.Status.ToLowerInvariant()}:{row.Id}",
                    Type = follow,
                    Timestamp = DateTime.SpecifyKind(followTs, DateTimeKind.Utc),
                    Title = follow == JourneyEventType.SurveyCompleted
                        ? (boat?.Title is { Length: > 0 } t2 ? $"Sea trial complete for {t2}" : "Sea trial complete")
                        : (boat?.Title is { Length: > 0 } t3 ? $"Sea trial on the books for {t3}" : "Sea trial on the books"),
                    Boat = boat,
                    Location = location,
                    ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                    ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                    Metadata =
                    {
                        [JourneyEventMetadataKeys.Status] = row.Status,
                    },
                };
                JourneyEventMetadata.Apply(followUp);
                events.Add(followUp);
            }
        }

        return events;
    }
}
