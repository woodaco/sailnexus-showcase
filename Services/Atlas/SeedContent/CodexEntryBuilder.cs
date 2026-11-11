using System.Text.Json;
using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Fluent builder for codex seed entries. Hides the JSON
/// serialization ceremony and the fixed "Published at seed time"
/// boilerplate so content packs can focus on the actual words.
///
/// Usage from a content pack:
/// <code>
/// yield return CodexEntryBuilder
///     .For(pillarIds, topicIds, "fundamentals", "points-of-sail")
///     .Slug("no-go-zone")
///     .Title("The No-Go Zone")
///     .Summary("The ~90° arc ...")
///     .Tier(CodexDifficultyTier.Deckhand)
///     .Minutes(5)
///     .Tags("wind", "points-of-sail")
///     .Prereqs("points-of-sail")
///     .Related("apparent-vs-true-wind")
///     .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
///     .Body(@"## Why you can't sail straight into the wind ...")
///     .Build();
/// </code>
/// </summary>
public class CodexEntryBuilder
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly int _pillarId;
    private readonly int _topicId;
    private string _slug = string.Empty;
    private string _title = string.Empty;
    private string? _subtitle;
    private string _summary = string.Empty;
    private string _body = string.Empty;
    private CodexDifficultyTier _tier = CodexDifficultyTier.Deckhand;
    private int _minutes = 5;
    private CodexVisualKind _visual = CodexVisualKind.Text;
    private string? _heroImageUrl;
    private string? _heroImageAttribution;
    private readonly List<string> _tags = new();
    private readonly List<string> _prereqs = new();
    private readonly List<string> _related = new();
    private readonly List<string> _anchors = new();
    private readonly List<object> _citations = new();

    private CodexEntryBuilder(int pillarId, int topicId)
    {
        _pillarId = pillarId;
        _topicId = topicId;
    }

    /// <summary>
    /// Resolves the pillar and topic ids from their slugs — the pack
    /// receives both dictionaries from <see cref="AtlasSeedContent"/>.
    /// Throws <see cref="KeyNotFoundException"/> if either slug is
    /// unknown so content authors get an immediate error instead of
    /// a silent mis-file.
    /// </summary>
    public static CodexEntryBuilder For(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds,
        string pillarSlug,
        string topicSlug)
    {
        if (!pillarIds.TryGetValue(pillarSlug, out var pid))
            throw new KeyNotFoundException($"Pillar slug '{pillarSlug}' not seeded — check PillarMap.HasData");
        var topicKey = $"{pillarSlug}:{topicSlug}";
        if (!topicIds.TryGetValue(topicKey, out var tid))
            throw new KeyNotFoundException($"Topic slug '{topicKey}' not seeded — check TopicMap.HasData");
        return new CodexEntryBuilder(pid, tid);
    }

    public CodexEntryBuilder Slug(string slug) { _slug = slug; return this; }
    public CodexEntryBuilder Title(string title) { _title = title; return this; }
    public CodexEntryBuilder Subtitle(string subtitle) { _subtitle = subtitle; return this; }
    public CodexEntryBuilder Summary(string summary) { _summary = summary; return this; }
    public CodexEntryBuilder Body(string mdx) { _body = mdx; return this; }
    public CodexEntryBuilder Tier(CodexDifficultyTier tier) { _tier = tier; return this; }
    public CodexEntryBuilder Minutes(int minutes) { _minutes = minutes; return this; }
    public CodexEntryBuilder Visual(CodexVisualKind kind) { _visual = kind; return this; }
    public CodexEntryBuilder HeroImage(string url, string? attribution = null)
    {
        _heroImageUrl = url;
        _heroImageAttribution = attribution;
        return this;
    }
    public CodexEntryBuilder Tags(params string[] tags) { _tags.AddRange(tags); return this; }
    public CodexEntryBuilder Prereqs(params string[] slugs) { _prereqs.AddRange(slugs); return this; }
    public CodexEntryBuilder Related(params string[] slugs) { _related.AddRange(slugs); return this; }

    /// <summary>
    /// Boat spec anchors this entry should show up under in the Boat
    /// Detail Lore tab. Format is <c>kind:value</c> in lowercase —
    /// e.g., <c>rig:sloop</c>, <c>keel:full</c>, <c>hull:monohull</c>,
    /// <c>designer:Robert Perry</c>, <c>builder:Hinckley</c>.
    /// </summary>
    public CodexEntryBuilder Anchors(params string[] anchors)
    {
        _anchors.AddRange(anchors);
        return this;
    }

    public CodexEntryBuilder Citation(string source, string? author = null, int? year = null, string? url = null)
    {
        _citations.Add(new { source, author, year, url });
        return this;
    }

    public CodexEntry Build()
    {
        if (string.IsNullOrWhiteSpace(_slug)) throw new InvalidOperationException("Slug required");
        if (string.IsNullOrWhiteSpace(_title)) throw new InvalidOperationException($"Title required for '{_slug}'");
        if (string.IsNullOrWhiteSpace(_summary)) throw new InvalidOperationException($"Summary required for '{_slug}'");
        if (string.IsNullOrWhiteSpace(_body)) throw new InvalidOperationException($"Body required for '{_slug}'");

        var now = DateTime.UtcNow;
        return new CodexEntry
        {
            Slug = _slug,
            PillarId = _pillarId,
            TopicId = _topicId,
            Title = _title,
            Subtitle = _subtitle,
            Summary = _summary,
            BodyMdx = _body,
            Difficulty = _tier,
            EstimatedMinutes = _minutes,
            VisualKind = _visual,
            HeroImageUrl = _heroImageUrl,
            HeroImageAttribution = _heroImageAttribution,
            TagsJson = JsonSerializer.Serialize(_tags, JsonOpts),
            PrerequisiteSlugsJson = JsonSerializer.Serialize(_prereqs, JsonOpts),
            RelatedEntrySlugsJson = JsonSerializer.Serialize(_related, JsonOpts),
            BoatAnchorSpecsJson = JsonSerializer.Serialize(_anchors, JsonOpts),
            SourceCitationsJson = JsonSerializer.Serialize(_citations, JsonOpts),
            Status = CodexStatus.Published,
            Version = 1,
            CreatedDate = now,
            PublishedDate = now,
        };
    }
}
