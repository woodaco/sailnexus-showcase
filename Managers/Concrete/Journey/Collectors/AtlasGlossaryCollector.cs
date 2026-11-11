using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects first-time glossary hovers into
/// <see cref="JourneyEventType.GlossaryTermLearned"/> events. Already
/// rate-limited at the write path (max 5 new terms per user per day)
/// so this collector does not need its own throttle.
/// </summary>
public class AtlasGlossaryCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AtlasGlossaryCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.GlossaryTermLearned,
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
                filter, JourneyCollectorFilterHelpers.AtlasGlossaryPrefix))
        {
            return Array.Empty<JourneyEvent>();
        }

        var query = _context.AtlasUserGlossaryTermStates
            .AsNoTracking()
            .Include(s => s.GlossaryTerm)
            .Where(s => s.UserId == userId);

        if (!string.IsNullOrEmpty(filter.ThreadKey))
        {
            var slug = filter.ThreadKey[JourneyCollectorFilterHelpers.AtlasGlossaryPrefix.Length..];
            query = query.Where(s => s.GlossaryTerm!.Slug == slug);
        }

        if (since.HasValue)
        {
            query = query.Where(s => s.FirstLearnedAt >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(s => s.FirstLearnedAt < until.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.FirstLearnedAt)
            .Take(limit)
            .ToListAsync(ct);

        return rows
            .Where(r => r.GlossaryTerm is not null)
            .Select(r =>
            {
                var e = new JourneyEvent
                {
                    Id = $"atlas-glossary:{r.Id}",
                    Type = JourneyEventType.GlossaryTermLearned,
                    Timestamp = DateTime.SpecifyKind(r.FirstLearnedAt, DateTimeKind.Utc),
                    Title = $"Learned: {r.GlossaryTerm!.Term}",
                    Subtitle = r.GlossaryTerm.ShortDefinition,
                    ThreadKey = $"atlas-glossary:{r.GlossaryTerm.Slug}",
                    ActionUrl = "/app/atlas/glossary",
                    Metadata = new Dictionary<string, object?>
                    {
                        ["glossaryTermSlug"] = r.GlossaryTerm.Slug,
                        ["rarity"] = (int)r.GlossaryTerm.Rarity,
                    },
                };
                JourneyEventMetadata.Apply(e);
                return e;
            })
            .ToList();
    }
}
