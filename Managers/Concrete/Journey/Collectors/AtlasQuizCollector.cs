using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects quiz pass and perfect-score events from
/// <c>Atlas_UserCodexEntryStates</c> into journey events.
/// A quiz is considered "passed" when BestQuizScorePct >= the quiz's
/// passing threshold (typically 60%), and "perfect" when == 100.
/// </summary>
public class AtlasQuizCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasQuizCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.QuizPassed,
        JourneyEventType.QuizPerfectScored,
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

        // Query states that have quiz attempts with passing scores
        var rowsQuery = _context.AtlasUserCodexEntryStates
            .AsNoTracking()
            .Include(s => s.CodexEntry)
            .Where(s => s.UserId == userId && s.BestQuizScorePct > 0 && s.QuizAttempts > 0);
        if (slugFilter is not null)
        {
            rowsQuery = rowsQuery.Where(s => s.CodexEntry!.Slug == slugFilter);
        }
        var rows = await rowsQuery
            .OrderByDescending(s => s.UpdatedDate)
            .Take(limit)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count * 2);

        foreach (var row in rows)
        {
            if (row.CodexEntry is null) continue;
            var entry = row.CodexEntry;

            // Quiz passed: BestQuizScorePct >= 60 (common threshold)
            if (row.BestQuizScorePct >= 60)
            {
                var passedAt = row.MasteredAt ?? row.UpdatedDate;
                if (InRange(passedAt, since, until))
                {
                    var e = new JourneyEvent
                    {
                        Id = $"atlas-quiz-pass:{row.Id}",
                        Type = JourneyEventType.QuizPassed,
                        Timestamp = DateTime.SpecifyKind(passedAt, DateTimeKind.Utc),
                        Title = $"Quiz passed: {entry.Title}",
                        Subtitle = $"Best score: {row.BestQuizScorePct}%",
                        ThreadKey = $"atlas:{entry.Slug}",
                        ActionUrl = $"/app/atlas/entry/{entry.Slug}",
                        Metadata = new Dictionary<string, object?>
                        {
                            ["codexEntryId"] = entry.Id,
                            ["codexEntrySlug"] = entry.Slug,
                            ["bestQuizScorePct"] = row.BestQuizScorePct,
                        },
                    };
                    JourneyEventMetadata.Apply(e);
                    events.Add(e);
                }
            }

            // Perfect score
            if (row.BestQuizScorePct == 100)
            {
                var perfectAt = row.MasteredAt ?? row.UpdatedDate;
                if (InRange(perfectAt, since, until))
                {
                    var e = new JourneyEvent
                    {
                        Id = $"atlas-quiz-perfect:{row.Id}",
                        Type = JourneyEventType.QuizPerfectScored,
                        Timestamp = DateTime.SpecifyKind(perfectAt, DateTimeKind.Utc),
                        Title = $"Perfect score: {entry.Title}",
                        Subtitle = "100% — flawless!",
                        ThreadKey = $"atlas:{entry.Slug}",
                        ActionUrl = $"/app/atlas/entry/{entry.Slug}",
                        IsMilestone = true,
                        Metadata = new Dictionary<string, object?>
                        {
                            ["codexEntryId"] = entry.Id,
                            ["codexEntrySlug"] = entry.Slug,
                        },
                    };
                    JourneyEventMetadata.Apply(e);
                    events.Add(e);
                }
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
