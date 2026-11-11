using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Atlas;
using SailNexus.Managers.Abstract.Atlas;
using SailNexus.Models.Atlas;
using SailNexus.Services;

namespace SailNexus.Managers.Concrete.Atlas;

/// <inheritdoc/>
public class AtlasEntryManager : IAtlasEntryManager
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;

    public AtlasEntryManager(
        SailboatNexusContext context,
        IUserService userService)
    {
        _context = context;
        _userService = userService;
    }

    public async Task<List<CodexEntryCardDto>> GetEntriesByPillarAsync(
        string pillarSlug,
        string? topicSlug,
        string? aspNetUserId,
        int limit,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit <= 0 ? 50 : limit, 1, 200);

        var pillar = await _context.AtlasPillars
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == pillarSlug, ct)
            ?? throw new KeyNotFoundException($"Pillar '{pillarSlug}' not found");

        int? topicId = null;
        if (!string.IsNullOrEmpty(topicSlug))
        {
            var topic = await _context.AtlasTopics
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.PillarId == pillar.Id && t.Slug == topicSlug, ct)
                ?? throw new KeyNotFoundException($"Topic '{topicSlug}' not found in pillar '{pillarSlug}'");
            topicId = topic.Id;
        }

        var query = _context.AtlasCodexEntries
            .AsNoTracking()
            .Include(e => e.Topic)
            .Where(e => e.PillarId == pillar.Id && e.Status == CodexStatus.Published);
        if (topicId.HasValue)
        {
            query = query.Where(e => e.TopicId == topicId.Value);
        }

        var entries = await query
            .OrderBy(e => e.Difficulty)
            .ThenBy(e => e.Title)
            .Take(limit)
            .ToListAsync(ct);

        // Per-user state for the returned entries.
        Dictionary<int, CodexEntryStateKind> userStates = new();
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var ids = entries.Select(e => e.Id).ToList();
            userStates = await _context.AtlasUserCodexEntryStates
                .Where(s => s.UserId == userId && ids.Contains(s.CodexEntryId))
                .ToDictionaryAsync(s => s.CodexEntryId, s => s.State, ct);
        }

        return entries.Select(e => new CodexEntryCardDto
        {
            Id = e.Id,
            Slug = e.Slug,
            Title = e.Title,
            Subtitle = e.Subtitle,
            Summary = e.Summary,
            PillarId = e.PillarId,
            PillarSlug = pillar.Slug,
            TopicId = e.TopicId,
            TopicSlug = e.Topic?.Slug ?? string.Empty,
            Difficulty = e.Difficulty,
            EstimatedMinutes = e.EstimatedMinutes,
            VisualKind = e.VisualKind,
            HeroImageUrl = e.HeroImageUrl,
            HasInteractiveLab = e.InteractiveLabId.HasValue,
            UserState = userStates.GetValueOrDefault(e.Id, CodexEntryStateKind.Unread),
        }).ToList();
    }

    public async Task<List<ConstellationEntryDto>> GetAllEntriesForConstellationAsync(
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var entries = await _context.AtlasCodexEntries
            .AsNoTracking()
            .Include(e => e.Pillar)
            .Include(e => e.Topic)
            .Where(e => e.Status == CodexStatus.Published)
            .ToListAsync(ct);

        Dictionary<int, CodexEntryStateKind> userStates = new();
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var ids = entries.Select(e => e.Id).ToList();
            userStates = await _context.AtlasUserCodexEntryStates
                .Where(s => s.UserId == userId && ids.Contains(s.CodexEntryId))
                .ToDictionaryAsync(s => s.CodexEntryId, s => s.State, ct);
        }

        return entries.Select(e => new ConstellationEntryDto
        {
            Id = e.Id,
            Slug = e.Slug,
            Title = e.Title,
            PillarId = e.PillarId,
            PillarSlug = e.Pillar?.Slug ?? string.Empty,
            TopicId = e.TopicId,
            TopicSlug = e.Topic?.Slug ?? string.Empty,
            Difficulty = e.Difficulty,
            EstimatedMinutes = e.EstimatedMinutes,
            UserState = userStates.GetValueOrDefault(e.Id, CodexEntryStateKind.Unread),
            PrerequisiteSlugs = AtlasJsonHelpers.DeserializeStringList(e.PrerequisiteSlugsJson),
        }).ToList();
    }

    public async Task<CodexEntryDto> GetEntryBySlugAsync(
        string slug,
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var entry = await _context.AtlasCodexEntries
            .AsNoTracking()
            .Include(e => e.Pillar)
            .Include(e => e.Topic)
            .Include(e => e.InteractiveLab)
            .FirstOrDefaultAsync(e => e.Slug == slug && e.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Codex entry '{slug}' not found");

        UserCodexEntryStateDto? userState = null;
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var state = await _context.AtlasUserCodexEntryStates
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == userId && s.CodexEntryId == entry.Id, ct);
            if (state is not null)
            {
                userState = new UserCodexEntryStateDto
                {
                    State = state.State,
                    LastQuizScorePct = state.LastQuizScorePct,
                    BestQuizScorePct = state.BestQuizScorePct,
                    QuizAttempts = state.QuizAttempts,
                    IsBookmarked = state.IsBookmarked,
                    FirstReadAt = state.FirstReadAt,
                    LastReadAt = state.LastReadAt,
                    MasteredAt = state.MasteredAt,
                    ReadCount = state.ReadCount,
                };
            }
        }

        // Lookup the published quiz (if any) attached to this entry so the
        // SPA doesn't have to infer `${slug}-quiz` by string convention.
        var quizSlug = await _context.AtlasQuizzes
            .AsNoTracking()
            .Where(q => q.CodexEntryId == entry.Id && q.Status == CodexStatus.Published)
            .OrderBy(q => q.Id)
            .Select(q => q.Slug)
            .FirstOrDefaultAsync(ct);

        // Compute adjacent entries in the same topic, ordered by
        // difficulty then title, for next/prev chapter navigation.
        var siblings = await _context.AtlasCodexEntries
            .AsNoTracking()
            .Where(e => e.TopicId == entry.TopicId && e.Status == CodexStatus.Published)
            .OrderBy(e => e.Difficulty)
            .ThenBy(e => e.Title)
            .Select(e => new { e.Slug, e.Title })
            .ToListAsync(ct);

        string? prevSlug = null, prevTitle = null, nextSlug = null, nextTitle = null;
        var idx = siblings.FindIndex(s => s.Slug == entry.Slug);
        if (idx > 0)
        {
            prevSlug = siblings[idx - 1].Slug;
            prevTitle = siblings[idx - 1].Title;
        }
        if (idx >= 0 && idx < siblings.Count - 1)
        {
            nextSlug = siblings[idx + 1].Slug;
            nextTitle = siblings[idx + 1].Title;
        }

        return new CodexEntryDto
        {
            Id = entry.Id,
            Slug = entry.Slug,
            PillarId = entry.PillarId,
            PillarSlug = entry.Pillar?.Slug ?? string.Empty,
            PillarName = entry.Pillar?.Name ?? string.Empty,
            TopicId = entry.TopicId,
            TopicSlug = entry.Topic?.Slug ?? string.Empty,
            TopicName = entry.Topic?.Name ?? string.Empty,
            Title = entry.Title,
            Subtitle = entry.Subtitle,
            Summary = entry.Summary,
            BodyMdx = entry.BodyMdx,
            Difficulty = entry.Difficulty,
            EstimatedMinutes = entry.EstimatedMinutes,
            VisualKind = entry.VisualKind,
            HeroImageUrl = entry.HeroImageUrl,
            HeroImageAttribution = entry.HeroImageAttribution,
            InteractiveLabId = entry.InteractiveLabId,
            InteractiveLabSlug = entry.InteractiveLab?.Slug,
            QuizSlug = quizSlug,
            HasQuiz = quizSlug is not null,
            Tags = AtlasJsonHelpers.DeserializeStringList(entry.TagsJson),
            PrerequisiteSlugs = AtlasJsonHelpers.DeserializeStringList(entry.PrerequisiteSlugsJson),
            RelatedEntrySlugs = AtlasJsonHelpers.DeserializeStringList(entry.RelatedEntrySlugsJson),
            BoatAnchorSpecs = AtlasJsonHelpers.DeserializeStringList(entry.BoatAnchorSpecsJson),
            Citations = AtlasJsonHelpers.DeserializeCitations(entry.SourceCitationsJson),
            PublishedDate = entry.PublishedDate,
            Version = entry.Version,
            UserState = userState,
            PreviousSlug = prevSlug,
            PreviousTitle = prevTitle,
            NextSlug = nextSlug,
            NextTitle = nextTitle,
        };
    }

    public async Task<BoatLoreDto> GetEntriesForBoatAsync(
        int boatId,
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var boat = await _context.Boats
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == boatId, ct)
            ?? throw new KeyNotFoundException($"Boat {boatId} not found");

        // Build the list of (kind, value) anchor keys this boat satisfies.
        // Matches codex entries that include any of these in their
        // BoatAnchorSpecsJson (strings of the form "kind:value").
        var anchors = new List<(string Kind, string Value, string Label)>();
        AddAnchor(anchors, "rig", boat.RigType, v => $"Your rig: {Titleize(v)}");
        AddAnchor(anchors, "keel", boat.KeelType, v => $"Your keel: {Titleize(v)} keel");
        AddAnchor(anchors, "hull", boat.HullType, v => $"Your hull: {Titleize(v)}");
        AddAnchor(anchors, "hull-material", boat.HullMaterial, v => $"Your hull material: {Titleize(v)}");
        AddAnchor(anchors, "designer", boat.Designer, v => $"Designer: {v}");
        AddAnchor(anchors, "builder", boat.Builder, v => $"Builder: {v}");

        if (anchors.Count == 0)
        {
            return new BoatLoreDto
            {
                BoatId = boat.Id,
                Make = boat.Make,
                Model = boat.Model,
            };
        }

        // Load all published entries (Phase 1 = ~15 rows, fine to filter
        // in-memory; later phases will add a computed column or index).
        var entries = await _context.AtlasCodexEntries
            .AsNoTracking()
            .Include(e => e.Topic)
            .Include(e => e.Pillar)
            .Where(e => e.Status == CodexStatus.Published)
            .ToListAsync(ct);

        // Per-user state for rendering read/mastered badges.
        Dictionary<int, CodexEntryStateKind> userStates = new();
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var ids = entries.Select(e => e.Id).ToList();
            userStates = await _context.AtlasUserCodexEntryStates
                .Where(s => s.UserId == userId && ids.Contains(s.CodexEntryId))
                .ToDictionaryAsync(s => s.CodexEntryId, s => s.State, ct);
        }

        var sections = new List<BoatLoreSectionDto>();
        var allMatchedIds = new HashSet<int>();

        foreach (var (kind, value, label) in anchors)
        {
            var anchorKey = $"{kind}:{value.ToLowerInvariant()}";
            var matches = entries
                .Where(e =>
                {
                    var specs = AtlasJsonHelpers.DeserializeStringList(e.BoatAnchorSpecsJson);
                    return specs.Any(s => s.Equals(anchorKey, StringComparison.OrdinalIgnoreCase));
                })
                .ToList();

            if (matches.Count == 0) continue;

            foreach (var e in matches) allMatchedIds.Add(e.Id);

            sections.Add(new BoatLoreSectionDto
            {
                Kind = kind,
                AnchorValue = value,
                Label = label,
                Entries = matches.Select(e => ToCardDto(e, userStates)).ToList(),
            });
        }

        // Flat dedupe for simple rendering.
        var all = entries
            .Where(e => allMatchedIds.Contains(e.Id))
            .OrderBy(e => e.Difficulty)
            .ThenBy(e => e.Title)
            .Select(e => ToCardDto(e, userStates))
            .ToList();

        return new BoatLoreDto
        {
            BoatId = boat.Id,
            Make = boat.Make,
            Model = boat.Model,
            Sections = sections,
            AllEntries = all,
        };
    }

    private static void AddAnchor(
        List<(string Kind, string Value, string Label)> list,
        string kind,
        string? rawValue,
        Func<string, string> labelFn)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return;
        var normalized = rawValue.Trim();
        list.Add((kind, normalized, labelFn(normalized)));
    }

    private static string Titleize(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return s;
        return char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();
    }

    private static CodexEntryCardDto ToCardDto(
        CodexEntry e,
        Dictionary<int, CodexEntryStateKind> userStates)
    {
        return new CodexEntryCardDto
        {
            Id = e.Id,
            Slug = e.Slug,
            Title = e.Title,
            Subtitle = e.Subtitle,
            Summary = e.Summary,
            PillarId = e.PillarId,
            PillarSlug = e.Pillar?.Slug ?? string.Empty,
            TopicId = e.TopicId,
            TopicSlug = e.Topic?.Slug ?? string.Empty,
            Difficulty = e.Difficulty,
            EstimatedMinutes = e.EstimatedMinutes,
            VisualKind = e.VisualKind,
            HeroImageUrl = e.HeroImageUrl,
            HasInteractiveLab = e.InteractiveLabId.HasValue,
            UserState = userStates.GetValueOrDefault(e.Id, CodexEntryStateKind.Unread),
        };
    }
}
