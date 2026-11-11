using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>Atlas_UserLabStates</c> into lab-started / completed /
/// mastered journey events. Interactive labs (knot tyer, points-of-sail,
/// COLREGS quiz, etc.) show up as waypoints on the voyage globe the
/// same way boat views do.
/// </summary>
public class AtlasLabCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasLabCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.InteractiveLabStarted,
        JourneyEventType.InteractiveLabCompleted,
        JourneyEventType.InteractiveLabMastered,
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
                filter, JourneyCollectorFilterHelpers.AtlasLabPrefix))
        {
            return Array.Empty<JourneyEvent>();
        }
        var slugFilter = string.IsNullOrEmpty(filter.ThreadKey)
            ? null
            : filter.ThreadKey[JourneyCollectorFilterHelpers.AtlasLabPrefix.Length..];

        var rowsQuery = _context.AtlasUserLabStates
            .AsNoTracking()
            .Include(s => s.InteractiveLab)
            .Where(s => s.UserId == userId);
        if (slugFilter is not null)
        {
            rowsQuery = rowsQuery.Where(s => s.InteractiveLab!.Slug == slugFilter);
        }
        var rows = await rowsQuery
            .OrderByDescending(s => s.UpdatedDate)
            .Take(limit)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count * 2);

        foreach (var row in rows)
        {
            if (row.InteractiveLab is null) continue;
            var lab = row.InteractiveLab;

            if (row.FirstStartedAt is DateTime started
                && InRange(started, since, until))
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-lab-start:{row.Id}",
                    Type = JourneyEventType.InteractiveLabStarted,
                    Timestamp = DateTime.SpecifyKind(started, DateTimeKind.Utc),
                    Title = $"Opened lab: {lab.Title}",
                    Subtitle = null,
                    ThreadKey = $"atlas-lab:{lab.Slug}",
                    ActionUrl = $"/app/atlas/lab/{lab.Slug}",
                };
                JourneyEventMetadata.Apply(e);
                events.Add(e);
            }

            if (row.State >= InteractiveLabCompletionState.Completed
                && row.FirstCompletedAt is DateTime completed
                && InRange(completed, since, until))
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-lab-complete:{row.Id}",
                    Type = JourneyEventType.InteractiveLabCompleted,
                    Timestamp = DateTime.SpecifyKind(completed, DateTimeKind.Utc),
                    Title = $"Completed: {lab.Title}",
                    Subtitle = $"Best score: {row.BestScorePct}%",
                    ThreadKey = $"atlas-lab:{lab.Slug}",
                    ActionUrl = $"/app/atlas/lab/{lab.Slug}",
                };
                JourneyEventMetadata.Apply(e);
                events.Add(e);
            }

            if (row.State == InteractiveLabCompletionState.Mastered
                && row.MasteredAt is DateTime mastered
                && InRange(mastered, since, until))
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-lab-master:{row.Id}",
                    Type = JourneyEventType.InteractiveLabMastered,
                    Timestamp = DateTime.SpecifyKind(mastered, DateTimeKind.Utc),
                    Title = $"Mastered: {lab.Title}",
                    Subtitle = $"Perfect or near-perfect — {row.BestScorePct}%",
                    ThreadKey = $"atlas-lab:{lab.Slug}",
                    ActionUrl = $"/app/atlas/lab/{lab.Slug}",
                };
                JourneyEventMetadata.Apply(e);
                events.Add(e);
            }
        }

        return events;
    }

    private static bool InRange(DateTime when, DateTime? since, DateTime? until)
    {
        if (since.HasValue && when < since.Value) return false;
        if (until.HasValue && when >= until.Value) return false;
        return true;
    }
}
