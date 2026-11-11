using System.Text.Json;
using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Fluent builder for glossary term seeds. Same ergonomics story as
/// <see cref="CodexEntryBuilder"/> — makes authoring hundreds of
/// terms readable without fighting serialization ceremony.
/// </summary>
public class GlossaryTermBuilder
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Static map of glossary term slug → codex entry slug, populated
    /// during seed content construction and consumed by
    /// <see cref="AtlasContentSeedRunner"/> to resolve FK links after
    /// all entities are inserted.
    /// </summary>
    public static readonly Dictionary<string, string> TermToEntrySlugMap = new();

    private readonly Dictionary<string, int> _pillarIds;
    private string _slug = string.Empty;
    private string _term = string.Empty;
    private string? _pronunciation;
    private string _shortDef = string.Empty;
    private string? _longDef;
    private readonly List<string> _aliases = new();
    private GlossaryRarity _rarity = GlossaryRarity.Common;
    private string? _pillarSlug;
    private string? _linkedEntrySlug;

    private GlossaryTermBuilder(Dictionary<string, int> pillarIds)
    {
        _pillarIds = pillarIds;
    }

    public static GlossaryTermBuilder New(Dictionary<string, int> pillarIds) =>
        new(pillarIds);

    public GlossaryTermBuilder Slug(string slug) { _slug = slug; return this; }
    public GlossaryTermBuilder Term(string term) { _term = term; return this; }
    public GlossaryTermBuilder Pronunciation(string pron) { _pronunciation = pron; return this; }
    public GlossaryTermBuilder ShortDef(string def) { _shortDef = def; return this; }
    public GlossaryTermBuilder LongDef(string def) { _longDef = def; return this; }
    public GlossaryTermBuilder Aliases(params string[] aliases) { _aliases.AddRange(aliases); return this; }
    public GlossaryTermBuilder Rarity(GlossaryRarity r) { _rarity = r; return this; }
    public GlossaryTermBuilder Pillar(string pillarSlug) { _pillarSlug = pillarSlug; return this; }

    /// <summary>
    /// Links this glossary term to a codex entry by slug. The slug is
    /// stored in <see cref="TermToEntrySlugMap"/> and resolved to a
    /// real FK by the seed runner after all entities are inserted.
    /// </summary>
    public GlossaryTermBuilder LinkedEntry(string codexEntrySlug)
    {
        _linkedEntrySlug = codexEntrySlug;
        return this;
    }

    public GlossaryTerm Build()
    {
        if (string.IsNullOrWhiteSpace(_slug)) throw new InvalidOperationException("Slug required");
        if (string.IsNullOrWhiteSpace(_term)) throw new InvalidOperationException($"Term required for '{_slug}'");
        if (string.IsNullOrWhiteSpace(_shortDef)) throw new InvalidOperationException($"ShortDefinition required for '{_slug}'");

        int? pillarId = null;
        if (!string.IsNullOrEmpty(_pillarSlug) && _pillarIds.TryGetValue(_pillarSlug, out var pid))
        {
            pillarId = pid;
        }

        if (!string.IsNullOrEmpty(_linkedEntrySlug))
        {
            TermToEntrySlugMap[_slug] = _linkedEntrySlug;
        }

        return new GlossaryTerm
        {
            Slug = _slug,
            Term = _term,
            Pronunciation = _pronunciation,
            ShortDefinition = _shortDef,
            LongDefinition = _longDef,
            AliasesJson = JsonSerializer.Serialize(_aliases, JsonOpts),
            Rarity = _rarity,
            PrimaryPillarId = pillarId,
            CreatedDate = DateTime.UtcNow,
        };
    }
}
