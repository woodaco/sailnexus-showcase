using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Atlas;
using SailNexus.Models.Atlas;
using SailNexus.Services;

namespace SailNexus.Managers.Concrete.Atlas;

/// <summary>
/// Shared JSON deserialization helpers used across the Atlas
/// manager family. Previously private statics on the partial-class
/// god-class — promoted to an internal static so each narrow
/// manager can reuse them without re-declaring.
/// </summary>
internal static class AtlasJsonHelpers
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static List<string> DeserializeStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static List<CodexCitationDto> DeserializeCitations(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<CodexCitationDto>>(json, JsonOptions) ?? new();
        }
        catch
        {
            return new();
        }
    }
}

/// <summary>
/// Per-user progress row plumbing and pillar-rollup queries shared
/// across <see cref="AtlasPillarManager"/>,
/// <see cref="AtlasGlossaryManager"/>, <see cref="AtlasEntryReadManager"/>,
/// <see cref="AtlasQuizManager"/>, and <see cref="AtlasHistoryManager"/>.
///
/// Encapsulates the streak-bump / rank-recompute / DTO-build logic that
/// every write path needs. Scoped per-request — uses the same
/// SailboatNexusContext as its consumers.
/// </summary>
public interface IAtlasProgressionWriter
{
    Task<UserAtlasProgress> GetOrCreateProgressRowAsync(int userId, CancellationToken ct);
    void ApplyStreakBump(UserAtlasProgress progress, DateTime now);
    void RecomputeRank(UserAtlasProgress progress, DateTime now);
    Task RecomputePillarTouchCountAsync(UserAtlasProgress progress, int userId, CancellationToken ct);
    Task<UserAtlasProgressDto> BuildProgressDtoAsync(UserAtlasProgress progress, CancellationToken ct);
    Task<Dictionary<int, int>> PillarEntryCountsAsync(CancellationToken ct);
    Task<Dictionary<int, int>> PillarTopicCountsAsync(CancellationToken ct);
    Task<Dictionary<int, (int Read, int Mastered)>> PillarUserRollupsAsync(string? aspNetUserId, CancellationToken ct);
    PillarDto ToPillarDto(
        Pillar p,
        Dictionary<int, int> entryCounts,
        Dictionary<int, int> topicCounts,
        Dictionary<int, (int Read, int Mastered)> rollups);
}

/// <inheritdoc/>
public class AtlasProgressionWriter : IAtlasProgressionWriter
{
    private readonly SailboatNexusContext _context;
    private readonly AtlasProgressionEngine _progression;
    private readonly IUserService _userService;

    public AtlasProgressionWriter(
        SailboatNexusContext context,
        AtlasProgressionEngine progression,
        IUserService userService)
    {
        _context = context;
        _progression = progression;
        _userService = userService;
    }

    public async Task<UserAtlasProgress> GetOrCreateProgressRowAsync(int userId, CancellationToken ct)
    {
        var progress = await _context.AtlasUserProgress
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (progress is null)
        {
            progress = new UserAtlasProgress
            {
                UserId = userId,
                CreatedDate = DateTime.UtcNow,
            };
            _context.AtlasUserProgress.Add(progress);
        }
        return progress;
    }

    /// <summary>
    /// Increment or reset the user's streak based on their last activity.
    /// Called on every successful XP-earning write.
    /// </summary>
    public void ApplyStreakBump(UserAtlasProgress progress, DateTime now)
    {
        var today = now.Date;
        var last = progress.LastActivityDate?.Date;
        if (last is null)
        {
            progress.StreakDays = 1;
        }
        else if (last == today)
        {
            if (progress.StreakDays < 1) progress.StreakDays = 1;
        }
        else if (last == today.AddDays(-1))
        {
            progress.StreakDays += 1;
        }
        else
        {
            progress.StreakDays = 1;
        }

        if (progress.StreakDays > progress.LongestStreakDays)
        {
            progress.LongestStreakDays = progress.StreakDays;
        }
        progress.LastActivityDate = now;
    }

    public void RecomputeRank(UserAtlasProgress progress, DateTime now)
    {
        var input = new RankEvaluationInput(
            XpTotal: progress.XpTotal,
            EntriesRead: progress.EntriesRead,
            LabsCompleted: progress.LabsCompleted,
            DistinctPillarsTouched: progress.DistinctPillarsTouched);
        var newRank = _progression.ComputeRank(input);
        if (newRank != progress.CurrentRank)
        {
            progress.CurrentRank = newRank;
            progress.CurrentRankReachedAt = now;
        }
    }

    public async Task RecomputePillarTouchCountAsync(
        UserAtlasProgress progress,
        int userId,
        CancellationToken ct)
    {
        var distinctPillars = await _context.AtlasUserCodexEntryStates
            .Where(s => s.UserId == userId && s.State >= CodexEntryStateKind.Read)
            .Join(_context.AtlasCodexEntries,
                s => s.CodexEntryId,
                e => e.Id,
                (s, e) => e.PillarId)
            .Distinct()
            .CountAsync(ct);
        progress.DistinctPillarsTouched = distinctPillars;
    }

    public async Task<UserAtlasProgressDto> BuildProgressDtoAsync(
        UserAtlasProgress progress,
        CancellationToken ct)
    {
        var snapshot = _progression.BuildSnapshot(progress);

        var pillars = await _context.AtlasPillars
            .AsNoTracking()
            .OrderBy(p => p.SortOrder)
            .ToListAsync(ct);

        var entryTotals = await PillarEntryCountsAsync(ct);

        var userStates = await _context.AtlasUserCodexEntryStates
            .Where(s => s.UserId == progress.UserId && s.State >= CodexEntryStateKind.Read)
            .Join(_context.AtlasCodexEntries,
                s => s.CodexEntryId,
                e => e.Id,
                (s, e) => new { e.PillarId, s.State })
            .GroupBy(x => x.PillarId)
            .Select(g => new
            {
                PillarId = g.Key,
                Read = g.Count(),
                Mastered = g.Count(x => x.State == CodexEntryStateKind.Mastered),
            })
            .ToDictionaryAsync(x => x.PillarId, x => (x.Read, x.Mastered), ct);

        var pillarProgress = pillars.Select(p => new PillarProgressDto
        {
            PillarId = p.Id,
            PillarSlug = p.Slug,
            PillarName = p.Name,
            EntriesTotal = entryTotals.GetValueOrDefault(p.Id, 0),
            EntriesRead = userStates.TryGetValue(p.Id, out var rm) ? rm.Read : 0,
            EntriesMastered = userStates.TryGetValue(p.Id, out var mr) ? mr.Mastered : 0,
            XpEarned = 0,
        }).ToList();

        return new UserAtlasProgressDto
        {
            XpTotal = snapshot.XpTotal,
            CurrentRank = snapshot.Rank,
            CurrentRankName = snapshot.RankName,
            CurrentRankReachedAt = progress.CurrentRankReachedAt,
            NextRankName = snapshot.NextRankName,
            XpIntoCurrentBand = snapshot.XpIntoCurrentBand,
            XpForNextRank = snapshot.XpForNextRank,
            NextRankRequirements = snapshot.NextRankRequirements is null
                ? null
                : new NextRankRequirementsDto
                {
                    XpRemaining = snapshot.NextRankRequirements.XpRemaining,
                    EntriesReadRemaining = snapshot.NextRankRequirements.EntriesReadRemaining,
                    LabsCompletedRemaining = snapshot.NextRankRequirements.LabsCompletedRemaining,
                    DistinctPillarsRemaining = snapshot.NextRankRequirements.DistinctPillarsRemaining,
                },
            EntriesRead = progress.EntriesRead,
            EntriesMastered = progress.EntriesMastered,
            GlossaryTermsLearned = progress.GlossaryTermsLearned,
            LabsCompleted = progress.LabsCompleted,
            LabsMastered = progress.LabsMastered,
            DistinctPillarsTouched = progress.DistinctPillarsTouched,
            StreakDays = progress.StreakDays,
            LongestStreakDays = progress.LongestStreakDays,
            LastActivityDate = progress.LastActivityDate,
            PillarProgress = pillarProgress,
        };
    }

    public async Task<Dictionary<int, int>> PillarEntryCountsAsync(CancellationToken ct) =>
        await _context.AtlasCodexEntries
            .Where(e => e.Status == CodexStatus.Published)
            .GroupBy(e => e.PillarId)
            .Select(g => new { PillarId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PillarId, x => x.Count, ct);

    public async Task<Dictionary<int, int>> PillarTopicCountsAsync(CancellationToken ct) =>
        await _context.AtlasTopics
            .GroupBy(t => t.PillarId)
            .Select(g => new { PillarId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PillarId, x => x.Count, ct);

    public async Task<Dictionary<int, (int Read, int Mastered)>> PillarUserRollupsAsync(
        string? aspNetUserId,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(aspNetUserId)) return new();

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        return await _context.AtlasUserCodexEntryStates
            .Where(s => s.UserId == userId && s.State >= CodexEntryStateKind.Read)
            .Join(_context.AtlasCodexEntries,
                s => s.CodexEntryId,
                e => e.Id,
                (s, e) => new { e.PillarId, s.State })
            .GroupBy(x => x.PillarId)
            .Select(g => new
            {
                PillarId = g.Key,
                Read = g.Count(),
                Mastered = g.Count(x => x.State == CodexEntryStateKind.Mastered),
            })
            .ToDictionaryAsync(x => x.PillarId, x => (x.Read, x.Mastered), ct);
    }

    public PillarDto ToPillarDto(
        Pillar p,
        Dictionary<int, int> entryCounts,
        Dictionary<int, int> topicCounts,
        Dictionary<int, (int Read, int Mastered)> rollups)
    {
        var (read, mastered) = rollups.TryGetValue(p.Id, out var r) ? r : (0, 0);
        return new PillarDto
        {
            Id = p.Id,
            Slug = p.Slug,
            Name = p.Name,
            Tagline = p.Tagline,
            Description = p.Description,
            IconName = p.IconName,
            GradientFrom = p.GradientFrom,
            GradientTo = p.GradientTo,
            SortOrder = p.SortOrder,
            EntryCount = entryCounts.GetValueOrDefault(p.Id, 0),
            TopicCount = topicCounts.GetValueOrDefault(p.Id, 0),
            EntriesReadByUser = read,
            EntriesMasteredByUser = mastered,
            ConstellationIauCode = p.ConstellationIauCode,
            ConstellationDisplayName = p.ConstellationDisplayName,
        };
    }
}
