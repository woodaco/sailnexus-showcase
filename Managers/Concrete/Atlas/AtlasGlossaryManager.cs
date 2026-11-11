using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Atlas;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract.Atlas;
using SailNexus.Models.Atlas;
using SailNexus.Services;
using SailNexus.Services.Atlas;
using SailNexus.Services.Journey;

namespace SailNexus.Managers.Concrete.Atlas;

/// <inheritdoc/>
public class AtlasGlossaryManager : IAtlasGlossaryManager
{
    // Rate limit on glossary-term-learned events per user per day.
    // Prevents Trie-hover spam from drowning the Voyage feed.
    private const int GlossaryLearnedPerDay = 5;

    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly AtlasProgressionEngine _progression;
    private readonly IAtlasProgressionWriter _progressionWriter;
    private readonly IAtlasLiveBroadcaster _liveBroadcaster;
    private readonly IJourneyLiveBroadcaster _journeyBroadcaster;

    public AtlasGlossaryManager(
        SailboatNexusContext context,
        IUserService userService,
        AtlasProgressionEngine progression,
        IAtlasProgressionWriter progressionWriter,
        IAtlasLiveBroadcaster liveBroadcaster,
        IJourneyLiveBroadcaster journeyBroadcaster)
    {
        _context = context;
        _userService = userService;
        _progression = progression;
        _progressionWriter = progressionWriter;
        _liveBroadcaster = liveBroadcaster;
        _journeyBroadcaster = journeyBroadcaster;
    }

    public async Task<List<GlossaryTermDto>> GetGlossaryAsync(CancellationToken ct = default)
    {
        // Projected query — avoids materializing the two nav entities and
        // then discarding everything except their Slug. On a cold EF pool
        // the old .Include() version cost 29s on first call (enough for the
        // frontend to abandon and log an OperationCanceledException);
        // projection knocks that to well under a second because EF builds
        // a single SELECT with two LEFT JOINs and constructs DTOs directly.
        var rows = await _context.AtlasGlossaryTerms
            .AsNoTracking()
            .OrderBy(g => g.Term)
            .Select(g => new
            {
                g.Id,
                g.Slug,
                g.Term,
                g.Pronunciation,
                g.ShortDefinition,
                g.LongDefinition,
                g.AliasesJson,
                g.Rarity,
                g.LinkedCodexEntryId,
                LinkedCodexEntrySlug = g.LinkedCodexEntry != null ? g.LinkedCodexEntry.Slug : null,
                g.PrimaryPillarId,
                PrimaryPillarSlug = g.PrimaryPillar != null ? g.PrimaryPillar.Slug : null,
                g.ImageUrl,
            })
            .ToListAsync(ct);

        return rows.Select(g => new GlossaryTermDto
        {
            Id = g.Id,
            Slug = g.Slug,
            Term = g.Term,
            Pronunciation = g.Pronunciation,
            ShortDefinition = g.ShortDefinition,
            LongDefinition = g.LongDefinition,
            Aliases = AtlasJsonHelpers.DeserializeStringList(g.AliasesJson),
            Rarity = g.Rarity,
            LinkedCodexEntryId = g.LinkedCodexEntryId,
            LinkedCodexEntrySlug = g.LinkedCodexEntrySlug,
            PrimaryPillarId = g.PrimaryPillarId,
            PrimaryPillarSlug = g.PrimaryPillarSlug,
            ImageUrl = g.ImageUrl,
        }).ToList();
    }

    public async Task<bool> RecordGlossaryHoverAsync(
        string termSlug,
        string aspNetUserId,
        CancellationToken ct = default)
    {
        var term = await _context.AtlasGlossaryTerms
            .FirstOrDefaultAsync(g => g.Slug == termSlug, ct)
            ?? throw new KeyNotFoundException($"Glossary term '{termSlug}' not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var state = await _context.AtlasUserGlossaryTermStates
            .FirstOrDefaultAsync(s => s.UserId == userId && s.GlossaryTermId == term.Id, ct);

        var isNewlyLearned = false;

        if (state is null)
        {
            // Rate limit first-time learns to prevent Trie-hover spam.
            var today = now.Date;
            var tomorrow = today.AddDays(1);
            var learnedToday = await _context.AtlasUserGlossaryTermStates
                .CountAsync(s => s.UserId == userId
                    && s.FirstLearnedAt >= today
                    && s.FirstLearnedAt < tomorrow, ct);

            if (learnedToday >= GlossaryLearnedPerDay)
            {
                return false;
            }

            state = new UserGlossaryTermState
            {
                UserId = userId,
                GlossaryTermId = term.Id,
                FirstLearnedAt = now,
                HoverCount = 1,
                LastHoverAt = now,
            };
            _context.AtlasUserGlossaryTermStates.Add(state);

            var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
            var rankBefore = progress.CurrentRank;
            var xp = _progression.GetGlossaryXp(term.Rarity);
            xp = _progression.ApplyStreakMultiplier(xp, progress.StreakDays);
            progress.XpTotal += xp;
            progress.GlossaryTermsLearned += 1;
            _progressionWriter.ApplyStreakBump(progress, now);
            _progressionWriter.RecomputeRank(progress, now);
            progress.UpdatedDate = now;

            isNewlyLearned = true;

            _ = _liveBroadcaster.BroadcastGlossaryTermLearnedAsync(
                aspNetUserId, term.Id, term.Term, xp, ct);
            _ = _liveBroadcaster.BroadcastXpAwardedAsync(
                aspNetUserId, xp, progress.XpTotal, $"Learned: {term.Term}", ct);
            _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
                aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

            // Journey feed fan-out — glossary learns show up on the voyage timeline.
            var journeyEvt = new JourneyEvent
            {
                Id = $"atlas-glossary:{state.Id}",
                Type = JourneyEventType.GlossaryTermLearned,
                Timestamp = now,
                Title = $"Learned: {term.Term}",
                Subtitle = term.ShortDefinition,
                ThreadKey = $"atlas-glossary:{term.Slug}",
                ActionUrl = "/app/atlas/glossary",
                Metadata = new Dictionary<string, object?>
                {
                    ["glossaryTermSlug"] = term.Slug,
                    ["rarity"] = (int)term.Rarity,
                },
            };
            _ = _journeyBroadcaster.BroadcastEventAsync(aspNetUserId, journeyEvt, ct);

            if (progress.CurrentRank > rankBefore)
            {
                var bandName = AtlasProgressionEngine.Bands
                    .First(b => b.Rank == progress.CurrentRank).Name;
                _ = _liveBroadcaster.BroadcastRankAdvancedAsync(
                    aspNetUserId, progress.CurrentRank, bandName, progress.XpTotal, ct);
            }
        }
        else
        {
            state.HoverCount += 1;
            state.LastHoverAt = now;
        }

        await _context.SaveChangesAsync(ct);
        return isNewlyLearned;
    }
}
