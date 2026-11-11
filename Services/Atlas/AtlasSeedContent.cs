using System.Reflection;
using SailNexus.Models.Atlas;
using SailNexus.Services.Atlas.SeedContent;

namespace SailNexus.Services.Atlas;

/// <summary>
/// Reflection-discovered aggregator for all atlas content packs.
/// Any class implementing <see cref="IAtlasContentPack"/> in the
/// <c>SailNexus.Services.Atlas.SeedContent</c> namespace is loaded
/// automatically — drop a new file, implement the interface, and
/// the content is live on next boot.
///
/// This design lets multiple content-authoring streams work in
/// parallel without fighting over one monolithic file, and lets
/// the atlas corpus grow from ~20 entries to 2,000+ without any
/// structural change.
///
/// Entry, glossary, and quiz deduplication happens downstream in
/// <see cref="AtlasContentSeedRunner"/> — packs may safely emit
/// overlapping slugs and the first-insert wins.
/// </summary>
internal static class AtlasSeedContent
{
    private static readonly Lazy<List<IAtlasContentPack>> _packs = new(LoadPacks);

    /// <summary>
    /// All codex entries contributed across every discovered content
    /// pack. Pillar and topic ids are resolved per pack so a single
    /// typo in one pack does not poison the rest of the corpus.
    /// </summary>
    public static List<CodexEntry> Entries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        var all = new List<CodexEntry>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetEntries(pillarIds, topicIds));
            }
            catch (Exception ex)
            {
                // One broken pack must not take down the whole seed.
                // Surface the pack id and the error so logs are
                // immediately actionable.
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' entry load failed: {ex}");
            }
        }
        return all;
    }

    public static List<GlossaryTerm> GlossaryTerms(Dictionary<string, int> pillarIds)
    {
        var all = new List<GlossaryTerm>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetGlossaryTerms(pillarIds));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' glossary load failed: {ex}");
            }
        }
        return all;
    }

    public static List<QuizSeedStub> QuizStubs()
    {
        var all = new List<QuizSeedStub>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetQuizzes());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' quiz load failed: {ex}");
            }
        }
        return all;
    }

    /// <summary>
    /// All historical ports contributed across every discovered content pack.
    /// </summary>
    public static List<HistoricalPort> HistoricalPorts()
    {
        var all = new List<HistoricalPort>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetHistoricalPorts());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' historical ports load failed: {ex}");
            }
        }
        return all;
    }

    /// <summary>
    /// All famous voyages contributed across every discovered content pack.
    /// </summary>
    public static List<FamousVoyage> FamousVoyages()
    {
        var all = new List<FamousVoyage>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetFamousVoyages());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' famous voyages load failed: {ex}");
            }
        }
        return all;
    }

    /// <summary>
    /// All voyage waypoints contributed across every discovered content pack.
    /// </summary>
    public static List<VoyageWaypointSeedStub> VoyageWaypoints()
    {
        var all = new List<VoyageWaypointSeedStub>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetVoyageWaypoints());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' voyage waypoints load failed: {ex}");
            }
        }
        return all;
    }

    /// <summary>
    /// All interactive lab seed stubs contributed across every discovered content pack.
    /// </summary>
    public static List<InteractiveLabSeedStub> InteractiveLabs()
    {
        var all = new List<InteractiveLabSeedStub>();
        foreach (var pack in _packs.Value)
        {
            try
            {
                all.AddRange(pack.GetInteractiveLabs());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Pack '{pack.PackId}' interactive labs load failed: {ex}");
            }
        }
        return all;
    }

    public static Quiz ResolveQuiz(
        QuizSeedStub stub,
        Dictionary<string, int> entryIdsBySlug)
    {
        var now = DateTime.UtcNow;
        int? targetId = null;
        if (!string.IsNullOrEmpty(stub.TargetEntrySlug)
            && entryIdsBySlug.TryGetValue(stub.TargetEntrySlug, out var id))
        {
            targetId = id;
        }

        return new Quiz
        {
            Slug = stub.Slug,
            Title = stub.Title,
            Description = stub.Description,
            CodexEntryId = targetId,
            QuestionsPerAttempt = stub.QuestionsPerAttempt,
            PassingScorePct = stub.PassingScorePct,
            Status = CodexStatus.Published,
            CreatedDate = now,
            Questions = stub.Questions.Select((q, i) => new QuizQuestion
            {
                Prompt = q.Prompt,
                ChoicesJson = System.Text.Json.JsonSerializer.Serialize(q.Choices),
                CorrectChoiceIndex = q.CorrectChoiceIndex,
                Explanation = q.Explanation,
                ImageUrl = q.ImageUrl,
                SortOrder = i,
                CreatedDate = now,
            }).ToList(),
        };
    }

    private static List<IAtlasContentPack> LoadPacks()
    {
        var packs = new List<IAtlasContentPack>();
        var interfaceType = typeof(IAtlasContentPack);
        var assembly = typeof(AtlasSeedContent).Assembly;

        foreach (var type in assembly.GetTypes())
        {
            if (!interfaceType.IsAssignableFrom(type)) continue;
            if (type.IsInterface || type.IsAbstract) continue;
            // Require a parameterless constructor so packs are
            // instantiable without DI.
            var ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor is null) continue;
            try
            {
                var instance = (IAtlasContentPack)ctor.Invoke(null);
                packs.Add(instance);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[AtlasSeedContent] Failed to instantiate pack {type.Name}: {ex}");
            }
        }
        // Stable load order: alphabetical by PackId.
        packs.Sort((a, b) => string.CompareOrdinal(a.PackId, b.PackId));
        return packs;
    }
}
