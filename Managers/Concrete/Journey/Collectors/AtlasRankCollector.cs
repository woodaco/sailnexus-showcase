using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Concrete.Atlas;
using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Emits <see cref="JourneyEventType.AtlasRankAdvanced"/> events when
/// the user's cached rank in <c>Atlas_UserProgress</c> has changed.
/// Only a single rank-advanced event is emitted at the
/// <c>CurrentRankReachedAt</c> timestamp — the rank ladder is
/// computed from the cache row, not from historical events.
/// </summary>
public class AtlasRankCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasRankCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.AtlasRankAdvanced,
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
        // Rank-advanced events carry no ThreadKey (global progression).
        // Any boat/thread filter excludes them.
        if (filter.HasAny)
        {
            return Array.Empty<JourneyEvent>();
        }

        var progress = await _context.AtlasUserProgress
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);

        if (progress is null
            || progress.CurrentRank == AtlasRank.Deckhand
            || progress.CurrentRankReachedAt is not DateTime reachedAt)
        {
            return Array.Empty<JourneyEvent>();
        }

        if (since.HasValue && reachedAt < since.Value) return Array.Empty<JourneyEvent>();
        if (until.HasValue && reachedAt >= until.Value) return Array.Empty<JourneyEvent>();

        var rankName = AtlasProgressionEngine.Bands
            .FirstOrDefault(b => b.Rank == progress.CurrentRank)?.Name
            ?? progress.CurrentRank.ToString();

        var evt = new JourneyEvent
        {
            Id = $"atlas-rank:{userId}:{(int)progress.CurrentRank}",
            Type = JourneyEventType.AtlasRankAdvanced,
            Timestamp = DateTime.SpecifyKind(reachedAt, DateTimeKind.Utc),
            Title = $"Rank earned: {rankName}",
            Subtitle = $"{progress.XpTotal:N0} XP · {progress.EntriesRead} chapters read",
            ThreadKey = null,
            ActionUrl = "/app/atlas",
            IsMilestone = true,
            MilestoneCode = $"atlas_rank_{(int)progress.CurrentRank}",
            Metadata = new Dictionary<string, object?>
            {
                ["atlasRank"] = (int)progress.CurrentRank,
                ["rankName"] = rankName,
                ["xpTotal"] = progress.XpTotal,
            },
        };
        JourneyEventMetadata.Apply(evt);
        return new[] { evt };
    }
}
