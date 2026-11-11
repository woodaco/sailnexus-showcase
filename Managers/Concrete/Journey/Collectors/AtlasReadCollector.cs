using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>Atlas_UserCodexEntryStates</c> rows into
/// <see cref="JourneyEventType.CodexEntryRead"/> and
/// <see cref="JourneyEventType.CodexEntryMastered"/> events. These
/// are what makes the atlas and the voyage feel like one timeline —
/// every chapter read becomes a waypoint on the hero globe.
/// </summary>
public class AtlasReadCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasReadCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.CodexEntryRead,
        JourneyEventType.CodexEntryMastered,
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
                filter, JourneyCollectorFilterHelpers.AtlasPrefix))
        {
            return Array.Empty<JourneyEvent>();
        }
        var slugFilter = string.IsNullOrEmpty(filter.ThreadKey)
            ? null
            : filter.ThreadKey[JourneyCollectorFilterHelpers.AtlasPrefix.Length..];

        var query = _context.AtlasUserCodexEntryStates
            .AsNoTracking()
            .Include(s => s.CodexEntry)
                .ThenInclude(e => e.Pillar)
            .Where(s => s.UserId == userId && s.State >= CodexEntryStateKind.Read);

        if (slugFilter is not null)
        {
            query = query.Where(s => s.CodexEntry!.Slug == slugFilter);
        }

        if (since.HasValue)
        {
            query = query.Where(s =>
                (s.FirstReadAt != null && s.FirstReadAt >= since.Value)
                || (s.MasteredAt != null && s.MasteredAt >= since.Value));
        }
        if (until.HasValue)
        {
            query = query.Where(s =>
                (s.FirstReadAt == null || s.FirstReadAt < until.Value)
                || (s.MasteredAt == null || s.MasteredAt < until.Value));
        }

        var rows = await query
            .OrderByDescending(s => s.UpdatedDate)
            .Take(limit)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count * 2);
        foreach (var row in rows)
        {
            if (row.CodexEntry is null) continue;
            var pillarName = row.CodexEntry.Pillar?.Name ?? "Atlas";

            // Every row that reached Read gets a "read" event.
            if (row.FirstReadAt is DateTime firstRead)
            {
                if (since.HasValue && firstRead < since.Value) { } // skip below
                else if (until.HasValue && firstRead >= until.Value) { }
                else
                {
                    var readEvt = new JourneyEvent
                    {
                        Id = $"atlas-read:{row.Id}",
                        Type = JourneyEventType.CodexEntryRead,
                        Timestamp = DateTime.SpecifyKind(firstRead, DateTimeKind.Utc),
                        Title = $"Read: {row.CodexEntry.Title}",
                        Subtitle = pillarName,
                        ThreadKey = $"atlas:{row.CodexEntry.Slug}",
                        ActionUrl = $"/app/atlas/entry/{row.CodexEntry.Slug}",
                        Metadata = new Dictionary<string, object?>
                        {
                            ["codexEntryId"] = row.CodexEntry.Id,
                            ["codexEntrySlug"] = row.CodexEntry.Slug,
                            ["pillarSlug"] = row.CodexEntry.Pillar?.Slug,
                            ["difficulty"] = (int)row.CodexEntry.Difficulty,
                        },
                    };
                    JourneyEventMetadata.Apply(readEvt);
                    events.Add(readEvt);
                }
            }

            // Mastery events are separate and fire at the mastery timestamp.
            if (row.State == CodexEntryStateKind.Mastered && row.MasteredAt is DateTime masteredAt)
            {
                if (since.HasValue && masteredAt < since.Value) continue;
                if (until.HasValue && masteredAt >= until.Value) continue;

                var masterEvt = new JourneyEvent
                {
                    Id = $"atlas-master:{row.Id}",
                    Type = JourneyEventType.CodexEntryMastered,
                    Timestamp = DateTime.SpecifyKind(masteredAt, DateTimeKind.Utc),
                    Title = $"Mastered: {row.CodexEntry.Title}",
                    Subtitle = $"{pillarName} · {row.BestQuizScorePct}% on the quiz",
                    ThreadKey = $"atlas:{row.CodexEntry.Slug}",
                    ActionUrl = $"/app/atlas/entry/{row.CodexEntry.Slug}",
                    IsMilestone = false,
                    Metadata = new Dictionary<string, object?>
                    {
                        ["codexEntryId"] = row.CodexEntry.Id,
                        ["codexEntrySlug"] = row.CodexEntry.Slug,
                        ["quizScorePct"] = row.BestQuizScorePct,
                        ["difficulty"] = (int)row.CodexEntry.Difficulty,
                    },
                };
                JourneyEventMetadata.Apply(masterEvt);
                events.Add(masterEvt);
            }
        }

        return events;
    }
}
