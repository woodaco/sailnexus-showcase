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
public class AtlasHistoryManager : IAtlasHistoryManager
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly AtlasProgressionEngine _progression;
    private readonly IAtlasProgressionWriter _progressionWriter;
    private readonly IAtlasLiveBroadcaster _liveBroadcaster;
    private readonly IJourneyLiveBroadcaster _journeyBroadcaster;

    public AtlasHistoryManager(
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

    public async Task<HistoryAtlasDataDto> GetHistoryAtlasDataAsync(CancellationToken ct = default)
    {
        var ports = await _context.AtlasHistoricalPorts
            .AsNoTracking()
            .Include(p => p.LinkedCodexEntry)
            .OrderBy(p => p.EraStartYear)
            .ToListAsync(ct);

        var voyages = await _context.AtlasFamousVoyages
            .AsNoTracking()
            .Include(v => v.LinkedCodexEntry)
            .Include(v => v.Waypoints.OrderBy(w => w.SortOrder))
            .OrderBy(v => v.StartYear)
            .ToListAsync(ct);

        return new HistoryAtlasDataDto
        {
            Ports = ports.Select(p => new HistoricalPortDto
            {
                Id = p.Id,
                Slug = p.Slug,
                Name = p.Name,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                EraStartYear = p.EraStartYear,
                EraEndYear = p.EraEndYear,
                Summary = p.Summary,
                LinkedCodexEntryId = p.LinkedCodexEntryId,
                LinkedCodexEntrySlug = p.LinkedCodexEntry?.Slug,
                CulturalArtworkUrl = p.CulturalArtworkUrl,
                CulturalArtworkAttribution = p.CulturalArtworkAttribution,
            }).ToList(),
            Voyages = voyages.Select(v => new FamousVoyageDto
            {
                Id = v.Id,
                Slug = v.Slug,
                Title = v.Title,
                StartYear = v.StartYear,
                EndYear = v.EndYear,
                PersonName = v.PersonName,
                VesselName = v.VesselName,
                TrackGeoJson = v.TrackGeoJson,
                Summary = v.Summary,
                LinkedCodexEntryId = v.LinkedCodexEntryId,
                LinkedCodexEntrySlug = v.LinkedCodexEntry?.Slug,
                DistanceNauticalMiles = v.DistanceNauticalMiles,
                CrewSize = v.CrewSize,
                VesselType = v.VesselType,
                VesselDescription = v.VesselDescription,
                Waypoints = v.Waypoints.OrderBy(w => w.SortOrder).Select(w => new VoyageWaypointDto
                {
                    Id = w.Id,
                    SortOrder = w.SortOrder,
                    Name = w.Name,
                    Latitude = w.Latitude,
                    Longitude = w.Longitude,
                    EventDescription = w.EventDescription,
                    EventDate = w.EventDate,
                    Kind = (int)w.Kind,
                }).ToList(),
            }).ToList(),
        };
    }

    public async Task<UserAtlasProgressDto> GetUserProgressAsync(
        string aspNetUserId,
        CancellationToken ct = default)
    {
        var userId = await _userService.GetUserIdAsync(aspNetUserId);

        var progress = await _context.AtlasUserProgress
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, ct)
            ?? new UserAtlasProgress { UserId = userId };

        return await _progressionWriter.BuildProgressDtoAsync(progress, ct);
    }

    public async Task<List<AtlasLabSummaryDto>> GetLabsAsync(
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var labs = await _context.AtlasInteractiveLabs
            .AsNoTracking()
            .Include(l => l.Pillar)
            .Where(l => l.Status == CodexStatus.Published)
            .OrderBy(l => l.Pillar.SortOrder)
            .ThenBy(l => l.Difficulty)
            .ThenBy(l => l.Title)
            .ToListAsync(ct);

        Dictionary<int, UserInteractiveLabState> stateById = new();
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var ids = labs.Select(l => l.Id).ToList();
            stateById = await _context.AtlasUserLabStates
                .AsNoTracking()
                .Where(s => s.UserId == userId && ids.Contains(s.InteractiveLabId))
                .ToDictionaryAsync(s => s.InteractiveLabId, ct);
        }

        return labs.Select(l => new AtlasLabSummaryDto
        {
            Id = l.Id,
            Slug = l.Slug,
            Title = l.Title,
            Summary = l.Description,
            PillarId = l.PillarId,
            PillarSlug = l.Pillar?.Slug ?? string.Empty,
            PillarName = l.Pillar?.Name ?? string.Empty,
            Kind = l.Kind,
            Difficulty = l.Difficulty,
            EstimatedMinutes = l.EstimatedMinutes,
            XpReward = l.XpReward,
            HeroImageUrl = l.HeroImageUrl,
            UserState = stateById.TryGetValue(l.Id, out var st) ? MapLabState(st) : null,
        }).ToList();
    }

    public async Task<AtlasLabDetailDto> GetLabBySlugAsync(
        string labSlug,
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var lab = await _context.AtlasInteractiveLabs
            .AsNoTracking()
            .Include(l => l.Pillar)
            .FirstOrDefaultAsync(l => l.Slug == labSlug && l.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Lab '{labSlug}' not found");

        AtlasLabUserStateDto? userState = null;
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var state = await _context.AtlasUserLabStates
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == userId && s.InteractiveLabId == lab.Id, ct);
            if (state is not null)
            {
                userState = MapLabState(state);
            }
        }

        return new AtlasLabDetailDto
        {
            Id = lab.Id,
            Slug = lab.Slug,
            Title = lab.Title,
            Description = lab.Description,
            PillarId = lab.PillarId,
            PillarSlug = lab.Pillar?.Slug ?? string.Empty,
            PillarName = lab.Pillar?.Name ?? string.Empty,
            Kind = lab.Kind,
            Difficulty = lab.Difficulty,
            EstimatedMinutes = lab.EstimatedMinutes,
            XpReward = lab.XpReward,
            XpReplayBonus = lab.XpReplayBonus,
            ConfigJson = lab.ConfigJson,
            HeroImageUrl = lab.HeroImageUrl,
            UserState = userState,
        };
    }

    private static AtlasLabUserStateDto MapLabState(UserInteractiveLabState s) => new()
    {
        State = s.State,
        Attempts = s.Attempts,
        BestScorePct = s.BestScorePct,
        LastScorePct = s.LastScorePct,
        FirstStartedAt = s.FirstStartedAt,
        FirstCompletedAt = s.FirstCompletedAt,
        MasteredAt = s.MasteredAt,
        LastAttemptAt = s.LastAttemptAt,
    };

    public async Task<LabCompletionResultDto> RecordLabCompletionAsync(
        string labSlug, string aspNetUserId, int scorePct, CancellationToken ct = default)
    {
        // W9-4: clamp score to [0, 100] and reject silently invalid values at the boundary.
        if (scorePct < 0 || scorePct > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scorePct), scorePct, "Lab score must be between 0 and 100 inclusive.");
        }

        var lab = await _context.AtlasInteractiveLabs
            .FirstOrDefaultAsync(l => l.Slug == labSlug && l.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Lab '{labSlug}' not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var state = await _context.AtlasUserLabStates
            .FirstOrDefaultAsync(s => s.UserId == userId && s.InteractiveLabId == lab.Id, ct);

        var isFirstCompletion = false;
        var didMaster = false;
        var xpAwarded = 0;

        if (state is null)
        {
            state = new UserInteractiveLabState
            {
                UserId = userId,
                InteractiveLabId = lab.Id,
                State = scorePct >= 90
                    ? InteractiveLabCompletionState.Mastered
                    : InteractiveLabCompletionState.Completed,
                Attempts = 1,
                BestScorePct = scorePct,
                LastScorePct = scorePct,
                FirstStartedAt = now,
                FirstCompletedAt = now,
                MasteredAt = scorePct >= 90 ? now : null,
                LastAttemptAt = now,
                CreatedDate = now,
                UpdatedDate = now,
            };
            _context.AtlasUserLabStates.Add(state);
            isFirstCompletion = true;
            didMaster = scorePct >= 90;
        }
        else
        {
            state.Attempts += 1;
            state.LastScorePct = scorePct;
            state.LastAttemptAt = now;
            state.UpdatedDate = now;

            if (scorePct > state.BestScorePct)
                state.BestScorePct = scorePct;

            if (state.State < InteractiveLabCompletionState.Completed)
            {
                state.State = InteractiveLabCompletionState.Completed;
                state.FirstCompletedAt ??= now;
                isFirstCompletion = true;
            }

            if (scorePct >= 90 && state.State < InteractiveLabCompletionState.Mastered)
            {
                state.State = InteractiveLabCompletionState.Mastered;
                state.MasteredAt = now;
                didMaster = true;
            }
        }

        var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
        var rankBefore = progress.CurrentRank;

        if (isFirstCompletion)
        {
            var baseXp = _progression.GetLabCompletionXp();
            xpAwarded += _progression.ApplyStreakMultiplier(baseXp, progress.StreakDays);
            progress.LabsCompleted += 1;
        }
        else if (scorePct > (state.BestScorePct - scorePct > 0 ? state.BestScorePct : 0))
        {
            // Replay with improved score
            xpAwarded += _progression.GetLabReplayBonus();
        }

        if (didMaster)
        {
            var masteryBonus = _progression.GetLabMasteryBonus();
            xpAwarded += _progression.ApplyStreakMultiplier(masteryBonus, progress.StreakDays);
            progress.LabsMastered += 1;
        }

        if (xpAwarded > 0)
            progress.XpTotal += xpAwarded;

        _progressionWriter.ApplyStreakBump(progress, now);
        _progressionWriter.RecomputeRank(progress, now);
        progress.UpdatedDate = now;

        await _context.SaveChangesAsync(ct);

        var rankAdvanced = progress.CurrentRank > rankBefore;
        var snapshotDto = await _progressionWriter.BuildProgressDtoAsync(progress, ct);

        // Broadcasts
        _ = _liveBroadcaster.BroadcastLabCompletedAsync(
            aspNetUserId, lab.Id, lab.Slug, lab.Title, scorePct, xpAwarded, ct);

        if (xpAwarded > 0)
        {
            _ = _liveBroadcaster.BroadcastXpAwardedAsync(
                aspNetUserId, xpAwarded, progress.XpTotal, $"Lab: {lab.Title}", ct);
        }

        if (didMaster)
        {
            _ = _liveBroadcaster.BroadcastLabMasteredAsync(
                aspNetUserId, lab.Id, lab.Slug, lab.Title, scorePct, xpAwarded, ct);
        }

        _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
            aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

        // Journey fan-out
        var journeyEvt = new JourneyEvent
        {
            Id = $"atlas-lab-complete:{state.Id}",
            Type = JourneyEventType.InteractiveLabCompleted,
            Timestamp = now,
            Title = $"Completed: {lab.Title}",
            Subtitle = $"{scorePct}% · +{xpAwarded} XP",
            ThreadKey = $"atlas-lab:{lab.Slug}",
            ActionUrl = $"/app/atlas/lab/{lab.Slug}",
            Metadata = new Dictionary<string, object?>
            {
                ["labId"] = lab.Id,
                ["labSlug"] = lab.Slug,
                ["scorePct"] = scorePct,
            },
        };
        _ = _journeyBroadcaster.BroadcastEventAsync(aspNetUserId, journeyEvt, ct);

        if (rankAdvanced)
        {
            var bandName = AtlasProgressionEngine.Bands
                .First(b => b.Rank == progress.CurrentRank).Name;
            _ = _liveBroadcaster.BroadcastRankAdvancedAsync(
                aspNetUserId, progress.CurrentRank, bandName, progress.XpTotal, ct);
        }

        return new LabCompletionResultDto
        {
            LabId = lab.Id,
            LabSlug = lab.Slug,
            ScorePct = scorePct,
            BestScorePct = state.BestScorePct,
            Attempts = state.Attempts,
            NewState = state.State,
            XpAwarded = xpAwarded,
            IsFirstCompletion = isFirstCompletion,
            DidMaster = didMaster,
            DidRankAdvance = rankAdvanced,
            NewRank = rankAdvanced ? progress.CurrentRank : null,
            Progress = snapshotDto,
        };
    }

    public async Task<HistoryInteractionResultDto> RecordPortDockAsync(
        int portId, string aspNetUserId, CancellationToken ct = default)
    {
        var port = await _context.AtlasHistoricalPorts
            .FirstOrDefaultAsync(p => p.Id == portId, ct)
            ?? throw new KeyNotFoundException($"Historical port {portId} not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var existing = await _context.AtlasUserHistoricalPortVisits
            .FirstOrDefaultAsync(v => v.UserId == userId && v.HistoricalPortId == portId, ct);

        if (existing is not null)
            return new HistoryInteractionResultDto { IsFirstVisit = false, XpAwarded = 0 };

        _context.AtlasUserHistoricalPortVisits.Add(new UserHistoricalPortVisit
        {
            UserId = userId,
            HistoricalPortId = portId,
            FirstVisitedAt = now,
        });

        var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
        var rankBefore = progress.CurrentRank;
        var xp = _progression.ApplyStreakMultiplier(5, progress.StreakDays);
        progress.XpTotal += xp;
        _progressionWriter.ApplyStreakBump(progress, now);
        _progressionWriter.RecomputeRank(progress, now);
        progress.UpdatedDate = now;

        await _context.SaveChangesAsync(ct);

        _ = _liveBroadcaster.BroadcastPortDockedAsync(aspNetUserId, portId, port.Name, xp, ct);
        _ = _liveBroadcaster.BroadcastXpAwardedAsync(
            aspNetUserId, xp, progress.XpTotal, $"Docked: {port.Name}", ct);
        _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
            aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

        var journeyEvt = new JourneyEvent
        {
            Id = $"atlas-port-dock:{portId}:{userId}",
            Type = JourneyEventType.HistoricalPortDocked,
            Timestamp = now,
            Title = $"Docked at {port.Name}",
            Subtitle = $"+{xp} XP",
            ThreadKey = $"atlas-history:{port.Slug}",
            ActionUrl = "/app/atlas/history",
            Metadata = new Dictionary<string, object?>
            {
                ["portId"] = portId,
                ["portSlug"] = port.Slug,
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

        return new HistoryInteractionResultDto { IsFirstVisit = true, XpAwarded = xp };
    }

    public async Task<HistoryInteractionResultDto> RecordVoyageExploreAsync(
        int voyageId, string aspNetUserId, CancellationToken ct = default)
    {
        var voyage = await _context.AtlasFamousVoyages
            .FirstOrDefaultAsync(v => v.Id == voyageId, ct)
            ?? throw new KeyNotFoundException($"Famous voyage {voyageId} not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var existing = await _context.AtlasUserFamousVoyageVisits
            .FirstOrDefaultAsync(v => v.UserId == userId && v.FamousVoyageId == voyageId, ct);

        if (existing is not null)
            return new HistoryInteractionResultDto { IsFirstVisit = false, XpAwarded = 0 };

        _context.AtlasUserFamousVoyageVisits.Add(new UserFamousVoyageVisit
        {
            UserId = userId,
            FamousVoyageId = voyageId,
            FirstExploredAt = now,
        });

        var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
        var rankBefore = progress.CurrentRank;
        var xp = _progression.ApplyStreakMultiplier(10, progress.StreakDays);
        progress.XpTotal += xp;
        _progressionWriter.ApplyStreakBump(progress, now);
        _progressionWriter.RecomputeRank(progress, now);
        progress.UpdatedDate = now;

        await _context.SaveChangesAsync(ct);

        _ = _liveBroadcaster.BroadcastVoyageExploredAsync(aspNetUserId, voyageId, voyage.Title, xp, ct);
        _ = _liveBroadcaster.BroadcastXpAwardedAsync(
            aspNetUserId, xp, progress.XpTotal, $"Explored: {voyage.Title}", ct);
        _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
            aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

        var journeyEvt = new JourneyEvent
        {
            Id = $"atlas-voyage-explore:{voyageId}:{userId}",
            Type = JourneyEventType.FamousVoyageExplored,
            Timestamp = now,
            Title = $"Explored: {voyage.Title}",
            Subtitle = $"+{xp} XP",
            ThreadKey = $"atlas-history:{voyage.Slug}",
            ActionUrl = "/app/atlas/history",
            Metadata = new Dictionary<string, object?>
            {
                ["voyageId"] = voyageId,
                ["voyageSlug"] = voyage.Slug,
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

        return new HistoryInteractionResultDto { IsFirstVisit = true, XpAwarded = xp };
    }
}
