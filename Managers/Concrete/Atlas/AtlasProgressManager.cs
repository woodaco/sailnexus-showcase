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
public class AtlasProgressManager : IAtlasProgressManager
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly AtlasProgressionEngine _progression;
    private readonly IAtlasProgressionWriter _progressionWriter;
    private readonly IAtlasLiveBroadcaster _liveBroadcaster;
    private readonly IJourneyLiveBroadcaster _journeyBroadcaster;

    public AtlasProgressManager(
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

    public async Task<MarkReadResultDto> MarkReadAsync(
        string entrySlug,
        string aspNetUserId,
        int secondsSpent,
        CancellationToken ct = default)
    {
        var entry = await _context.AtlasCodexEntries
            .FirstOrDefaultAsync(e => e.Slug == entrySlug && e.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Codex entry '{entrySlug}' not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var state = await _context.AtlasUserCodexEntryStates
            .FirstOrDefaultAsync(s => s.UserId == userId && s.CodexEntryId == entry.Id, ct);

        var isFirstRead = state is null || state.State < CodexEntryStateKind.Read;
        var xpAwarded = 0;

        if (state is null)
        {
            state = new UserCodexEntryState
            {
                UserId = userId,
                CodexEntryId = entry.Id,
                State = CodexEntryStateKind.Read,
                FirstReadAt = now,
                LastReadAt = now,
                ReadCount = 1,
                SecondsSpent = Math.Max(0, secondsSpent),
                CreatedDate = now,
                UpdatedDate = now,
            };
            _context.AtlasUserCodexEntryStates.Add(state);
        }
        else
        {
            if (state.State < CodexEntryStateKind.Read)
            {
                state.State = CodexEntryStateKind.Read;
            }
            state.LastReadAt = now;
            state.ReadCount += 1;
            state.SecondsSpent += Math.Max(0, secondsSpent);
            state.FirstReadAt ??= now;
            state.UpdatedDate = now;
        }

        // Update the per-user progress cache row.
        var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
        var rankBefore = progress.CurrentRank;

        if (isFirstRead)
        {
            var baseXp = _progression.GetReadXp(entry.Difficulty);
            xpAwarded = _progression.ApplyStreakMultiplier(baseXp, progress.StreakDays);
            progress.XpTotal += xpAwarded;
            progress.EntriesRead += 1;
        }

        _progressionWriter.ApplyStreakBump(progress, now);

        // Save the entry state first so the distinct-pillars recompute sees it.
        await _context.SaveChangesAsync(ct);

        await _progressionWriter.RecomputePillarTouchCountAsync(progress, userId, ct);
        _progressionWriter.RecomputeRank(progress, now);
        progress.UpdatedDate = now;
        await _context.SaveChangesAsync(ct);

        var rankAdvanced = progress.CurrentRank > rankBefore;
        var snapshotDto = await _progressionWriter.BuildProgressDtoAsync(progress, ct);

        // Live broadcasts — fire-and-forget, failures swallowed inside.
        if (isFirstRead && xpAwarded > 0)
        {
            _ = _liveBroadcaster.BroadcastEntryReadAsync(
                aspNetUserId, entry.Id, entry.Slug, entry.Title, xpAwarded, ct);
            _ = _liveBroadcaster.BroadcastXpAwardedAsync(
                aspNetUserId, xpAwarded, progress.XpTotal, $"Read: {entry.Title}", ct);
            _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
                aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

            // And fan out as a JourneyEvent so the Voyage hero globe
            // flashes a new waypoint in real time (same pipeline as
            // boat views and favorites).
            var journeyEvt = new JourneyEvent
            {
                Id = $"atlas-read:{state.Id}",
                Type = JourneyEventType.CodexEntryRead,
                Timestamp = now,
                Title = $"Read: {entry.Title}",
                Subtitle = $"+{xpAwarded} XP",
                ThreadKey = $"atlas:{entry.Slug}",
                ActionUrl = $"/app/atlas/entry/{entry.Slug}",
                Metadata = new Dictionary<string, object?>
                {
                    ["codexEntryId"] = entry.Id,
                    ["codexEntrySlug"] = entry.Slug,
                    ["pillarSlug"] = entry.Pillar?.Slug,
                    ["difficulty"] = (int)entry.Difficulty,
                },
            };
            _ = _journeyBroadcaster.BroadcastEventAsync(aspNetUserId, journeyEvt, ct);
        }
        if (rankAdvanced)
        {
            var bandName = AtlasProgressionEngine.Bands
                .First(b => b.Rank == progress.CurrentRank).Name;
            _ = _liveBroadcaster.BroadcastRankAdvancedAsync(
                aspNetUserId, progress.CurrentRank, bandName, progress.XpTotal, ct);

            // Synthesize a commendation so the existing rank-up
            // ceremony on the Voyage page fires.
            var milestone = new JourneyMilestone
            {
                Code = $"atlas_rank_{(int)progress.CurrentRank}",
                Name = $"Rank Earned: {bandName}",
                Description = $"Advanced to {bandName} — {progress.XpTotal:N0} XP",
                Rarity = JourneyMilestoneRarity.Rare,
                IsUnlocked = true,
                Progress = 1,
                Target = 1,
                UnlockedAt = now,
            };
            _ = _journeyBroadcaster.BroadcastMilestoneAsync(aspNetUserId, milestone, ct);
        }

        return new MarkReadResultDto
        {
            CodexEntryId = entry.Id,
            CodexEntrySlug = entry.Slug,
            NewState = state.State,
            XpAwarded = xpAwarded,
            IsFirstRead = isFirstRead,
            DidRankAdvance = rankAdvanced,
            NewRank = rankAdvanced ? progress.CurrentRank : null,
            Progress = snapshotDto,
        };
    }

    public async Task<bool> ToggleBookmarkAsync(
        string entrySlug,
        string aspNetUserId,
        CancellationToken ct = default)
    {
        var entry = await _context.AtlasCodexEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Slug == entrySlug && e.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Codex entry '{entrySlug}' not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var state = await _context.AtlasUserCodexEntryStates
            .FirstOrDefaultAsync(s => s.UserId == userId && s.CodexEntryId == entry.Id, ct);

        if (state is null)
        {
            state = new UserCodexEntryState
            {
                UserId = userId,
                CodexEntryId = entry.Id,
                IsBookmarked = true,
                CreatedDate = now,
                UpdatedDate = now,
            };
            _context.AtlasUserCodexEntryStates.Add(state);
        }
        else
        {
            state.IsBookmarked = !state.IsBookmarked;
            state.UpdatedDate = now;
        }

        await _context.SaveChangesAsync(ct);
        return state.IsBookmarked;
    }
}
