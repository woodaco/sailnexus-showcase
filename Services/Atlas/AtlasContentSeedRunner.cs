using System.Security.Cryptography;
using System.Text;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Jobs.Atlas;
using SailNexus.Models.Atlas;
using SailNexus.Services.Atlas.SeedContent;

namespace SailNexus.Services.Atlas;

/// <summary>
/// Idempotent startup seeder for the atlas content corpus. Discovers
/// all <see cref="SeedContent.IAtlasContentPack"/> implementations
/// via <see cref="AtlasSeedContent"/> and upserts entries, glossary
/// terms, quizzes, ports, and voyages.
///
/// Unlike user-configurable settings, atlas content is code-driven
/// educational material that should always reflect the latest codebase.
/// Existing rows are updated when the seed data changes.
///
/// Resilient: each content pack is processed independently so one
/// broken pack never blocks the rest. Per-entity error logging makes
/// it clear which slug caused the failure.
/// </summary>
public class AtlasContentSeedRunner : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AtlasContentSeedRunner> _logger;

    public AtlasContentSeedRunner(
        IServiceProvider serviceProvider,
        ILogger<AtlasContentSeedRunner> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            await SeedContentAsync(scope.ServiceProvider, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Atlas content seed runner failed; continuing startup without seed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Runs the full idempotent content upsert (entries, glossary, quizzes,
    /// ports, voyages, waypoints, labs) against the scoped
    /// <see cref="SailboatNexusContext"/>. Runs at boot via
    /// <see cref="StartAsync"/> and on demand from the E2E test-fixtures
    /// surface after a database reset wiped the corpus. Requires the pillar
    /// taxonomy to be present already; returns <c>false</c> when it is not.
    /// </summary>
    public async Task<bool> SeedContentAsync(IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        var db = scopedServices.GetRequiredService<SailboatNexusContext>();
        {
            if (!await db.AtlasPillars.AnyAsync(cancellationToken))
            {
                _logger.LogInformation(
                    "Atlas seed runner: no pillars present, skipping content seed (run the migration first).");
                return false;
            }

            GlossaryTermBuilder.TermToEntrySlugMap.Clear();

            var pillarIds = await db.AtlasPillars
                .ToDictionaryAsync(p => p.Slug, p => p.Id, cancellationToken);
            var topicIds = await db.AtlasTopics
                .Include(t => t.Pillar)
                .ToDictionaryAsync(
                    t => $"{t.Pillar.Slug}:{t.Slug}",
                    t => t.Id,
                    cancellationToken);

            _logger.LogInformation(
                "Atlas seed runner: loaded {PillarCount} pillars and {TopicCount} topics",
                pillarIds.Count, topicIds.Count);

            int totalEntriesAdded = 0, totalEntriesUpdated = 0;
            int totalTermsAdded = 0, totalTermsUpdated = 0;
            int totalQuizzesAdded = 0;
            int totalPortsAdded = 0, totalPortsUpdated = 0;
            int totalVoyagesAdded = 0, totalVoyagesUpdated = 0;
            int totalWaypointsAdded = 0, totalWaypointsUpdated = 0, totalWaypointsRemoved = 0;
            int totalLabsAdded = 0, totalLabsUpdated = 0;

            // ── Upsert codex entries ───────────────────────────────────
            var allEntries = AtlasSeedContent.Entries(pillarIds, topicIds);
            var existingEntries = await db.AtlasCodexEntries
                .ToDictionaryAsync(e => e.Slug, e => e, cancellationToken);
            foreach (var entry in allEntries)
            {
                try
                {
                    if (existingEntries.TryGetValue(entry.Slug, out var existing))
                    {
                        if (UpdateCodexEntry(existing, entry))
                        {
                            await db.SaveChangesAsync(cancellationToken);
                            totalEntriesUpdated++;
                        }
                    }
                    else
                    {
                        db.AtlasCodexEntries.Add(entry);
                        await db.SaveChangesAsync(cancellationToken);
                        existingEntries[entry.Slug] = entry;
                        totalEntriesAdded++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to upsert entry '{Slug}'; skipping", entry.Slug);
                    DetachAdded<CodexEntry>(db);
                }
            }

            // ── Upsert glossary terms ──────────────────────────────────
            var allTerms = AtlasSeedContent.GlossaryTerms(pillarIds);
            var existingTerms = await db.AtlasGlossaryTerms
                .ToDictionaryAsync(g => g.Slug, g => g, cancellationToken);
            foreach (var term in allTerms)
            {
                try
                {
                    if (existingTerms.TryGetValue(term.Slug, out var existing))
                    {
                        if (UpdateGlossaryTerm(existing, term))
                        {
                            await db.SaveChangesAsync(cancellationToken);
                            totalTermsUpdated++;
                        }
                    }
                    else
                    {
                        db.AtlasGlossaryTerms.Add(term);
                        await db.SaveChangesAsync(cancellationToken);
                        existingTerms[term.Slug] = term;
                        totalTermsAdded++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to upsert glossary term '{Slug}'; skipping", term.Slug);
                    DetachAdded<GlossaryTerm>(db);
                }
            }

            // ── Insert missing quizzes (needs entry IDs resolved) ─────
            var freshEntries = await db.AtlasCodexEntries
                .ToDictionaryAsync(e => e.Slug, e => e.Id, cancellationToken);
            var existingQuizSlugs = new HashSet<string>(
                await db.AtlasQuizzes.Select(q => q.Slug).ToListAsync(cancellationToken));
            var quizStubs = AtlasSeedContent.QuizStubs();
            foreach (var stub in quizStubs)
            {
                if (existingQuizSlugs.Contains(stub.Slug)) continue;
                try
                {
                    var quiz = AtlasSeedContent.ResolveQuiz(stub, freshEntries);
                    db.AtlasQuizzes.Add(quiz);
                    await db.SaveChangesAsync(cancellationToken);
                    existingQuizSlugs.Add(stub.Slug);
                    totalQuizzesAdded++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to insert quiz '{Slug}'; skipping", stub.Slug);
                    foreach (var tracked in db.ChangeTracker.Entries()
                        .Where(e => e.State == EntityState.Added))
                    {
                        tracked.State = EntityState.Detached;
                    }
                }
            }

            // ── Resolve glossary term → codex entry links ────────────
            var totalLinksResolved = 0;
            if (GlossaryTermBuilder.TermToEntrySlugMap.Count > 0)
            {
                var entryIdsBySlug = await db.AtlasCodexEntries
                    .ToDictionaryAsync(e => e.Slug, e => e.Id, cancellationToken);

                foreach (var (termSlug, entrySlug) in GlossaryTermBuilder.TermToEntrySlugMap)
                {
                    if (!entryIdsBySlug.TryGetValue(entrySlug, out var entryId)) continue;
                    try
                    {
                        var term = await db.AtlasGlossaryTerms
                            .FirstOrDefaultAsync(t => t.Slug == termSlug, cancellationToken);
                        if (term != null && term.LinkedCodexEntryId != entryId)
                        {
                            term.LinkedCodexEntryId = entryId;
                            await db.SaveChangesAsync(cancellationToken);
                            totalLinksResolved++;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "Atlas seed: failed to link glossary term '{TermSlug}' → entry '{EntrySlug}'; skipping",
                            termSlug, entrySlug);
                    }
                }
            }

            // ── Upsert historical ports ────────────────────────────────
            var allPorts = AtlasSeedContent.HistoricalPorts();
            var existingPorts = await db.AtlasHistoricalPorts
                .ToDictionaryAsync(p => p.Slug, p => p, cancellationToken);
            foreach (var port in allPorts)
            {
                try
                {
                    if (existingPorts.TryGetValue(port.Slug, out var existing))
                    {
                        if (UpdateHistoricalPort(existing, port))
                        {
                            await db.SaveChangesAsync(cancellationToken);
                            totalPortsUpdated++;
                        }
                    }
                    else
                    {
                        db.AtlasHistoricalPorts.Add(port);
                        await db.SaveChangesAsync(cancellationToken);
                        existingPorts[port.Slug] = port;
                        totalPortsAdded++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to upsert historical port '{Slug}'; skipping", port.Slug);
                    DetachAdded<HistoricalPort>(db);
                }
            }

            // ── Upsert famous voyages ──────────────────────────────────
            var allVoyages = AtlasSeedContent.FamousVoyages();
            var existingVoyages = await db.AtlasFamousVoyages
                .ToDictionaryAsync(v => v.Slug, v => v, cancellationToken);
            foreach (var voyage in allVoyages)
            {
                try
                {
                    if (existingVoyages.TryGetValue(voyage.Slug, out var existing))
                    {
                        if (UpdateFamousVoyage(existing, voyage))
                        {
                            await db.SaveChangesAsync(cancellationToken);
                            totalVoyagesUpdated++;
                        }
                    }
                    else
                    {
                        db.AtlasFamousVoyages.Add(voyage);
                        await db.SaveChangesAsync(cancellationToken);
                        existingVoyages[voyage.Slug] = voyage;
                        totalVoyagesAdded++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to upsert famous voyage '{Slug}'; skipping", voyage.Slug);
                    DetachAdded<FamousVoyage>(db);
                }
            }

            // ── Upsert voyage waypoints ──────────────────────────────
            var allWaypoints = AtlasSeedContent.VoyageWaypoints();
            var waypointsByVoyage = allWaypoints.GroupBy(w => w.VoyageSlug);

            foreach (var group in waypointsByVoyage)
            {
                if (!existingVoyages.TryGetValue(group.Key, out var voyage))
                {
                    _logger.LogWarning("Atlas seed: waypoints reference unknown voyage '{Slug}'; skipping", group.Key);
                    continue;
                }

                try
                {
                    var existingWps = await db.AtlasVoyageWaypoints
                        .Where(w => w.FamousVoyageId == voyage.Id)
                        .ToListAsync(cancellationToken);

                    var seedList = group.OrderBy(w => w.SortOrder).ToList();

                    var seedOrders = seedList.Select(s => s.SortOrder).ToHashSet();
                    var toRemove = existingWps.Where(w => !seedOrders.Contains(w.SortOrder)).ToList();
                    if (toRemove.Count > 0)
                    {
                        db.AtlasVoyageWaypoints.RemoveRange(toRemove);
                        totalWaypointsRemoved += toRemove.Count;
                    }

                    // Upsert each seed waypoint
                    foreach (var seed in seedList)
                    {
                        var existing = existingWps.FirstOrDefault(w => w.SortOrder == seed.SortOrder);
                        if (existing is null)
                        {
                            db.AtlasVoyageWaypoints.Add(new VoyageWaypoint
                            {
                                FamousVoyageId = voyage.Id,
                                SortOrder = seed.SortOrder,
                                Name = seed.Name,
                                Latitude = seed.Latitude,
                                Longitude = seed.Longitude,
                                EventDescription = seed.EventDescription,
                                EventDate = seed.EventDate,
                                Kind = (VoyageWaypointKind)seed.Kind,
                            });
                            totalWaypointsAdded++;
                        }
                        else
                        {
                            bool changed = false;
                            if (existing.Name != seed.Name) { existing.Name = seed.Name; changed = true; }
                            if (existing.Latitude != seed.Latitude) { existing.Latitude = seed.Latitude; changed = true; }
                            if (existing.Longitude != seed.Longitude) { existing.Longitude = seed.Longitude; changed = true; }
                            if (existing.EventDescription != seed.EventDescription) { existing.EventDescription = seed.EventDescription; changed = true; }
                            if (existing.EventDate != seed.EventDate) { existing.EventDate = seed.EventDate; changed = true; }
                            if (existing.Kind != (VoyageWaypointKind)seed.Kind) { existing.Kind = (VoyageWaypointKind)seed.Kind; changed = true; }
                            if (changed) totalWaypointsUpdated++;
                        }
                    }

                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Atlas seed: failed to upsert waypoints for voyage '{Slug}'", group.Key);
                }
            }

            // ── Upsert interactive labs ───────────────────────────────
            var allLabs = AtlasSeedContent.InteractiveLabs();
            var existingLabs = await db.AtlasInteractiveLabs
                .ToDictionaryAsync(l => l.Slug, l => l, cancellationToken);
            foreach (var stub in allLabs)
            {
                if (!pillarIds.TryGetValue(stub.PillarSlug, out var labPillarId))
                {
                    _logger.LogWarning(
                        "Atlas seed: lab '{Slug}' references unknown pillar '{PillarSlug}'; skipping",
                        stub.Slug, stub.PillarSlug);
                    continue;
                }

                try
                {
                    if (existingLabs.TryGetValue(stub.Slug, out var existingLab))
                    {
                        if (UpdateInteractiveLab(existingLab, stub, labPillarId))
                        {
                            await db.SaveChangesAsync(cancellationToken);
                            totalLabsUpdated++;
                        }
                    }
                    else
                    {
                        var lab = new InteractiveLab
                        {
                            Slug = stub.Slug,
                            Title = stub.Title,
                            Description = stub.Description,
                            PillarId = labPillarId,
                            Kind = stub.Kind,
                            Difficulty = stub.Difficulty,
                            EstimatedMinutes = stub.EstimatedMinutes,
                            XpReward = stub.XpReward,
                            XpReplayBonus = stub.XpReplayBonus,
                            ConfigJson = stub.ConfigJson,
                            Status = CodexStatus.Published,
                        };
                        db.AtlasInteractiveLabs.Add(lab);
                        await db.SaveChangesAsync(cancellationToken);
                        existingLabs[stub.Slug] = lab;
                        totalLabsAdded++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Atlas seed: failed to upsert interactive lab '{Slug}'; skipping", stub.Slug);
                    DetachAdded<InteractiveLab>(db);
                }
            }

            _logger.LogInformation(
                "Atlas seed complete. Entries: +{EntryAdds}/~{EntryUpdates}/{EntryTotal}, " +
                "Glossary: +{TermAdds}/~{TermUpdates}/{TermTotal}, Quizzes: +{QuizAdds}, " +
                "Links: {LinksResolved}/{LinksTotal}, " +
                "Ports: +{PortAdds}/~{PortUpdates}/{PortTotal}, " +
                "Voyages: +{VoyageAdds}/~{VoyageUpdates}/{VoyageTotal}, " +
                "Waypoints: +{WpAdds}/~{WpUpdates}/-{WpRemoves}/{WpTotal}, " +
                "Labs: +{LabAdds}/~{LabUpdates}/{LabTotal}",
                totalEntriesAdded, totalEntriesUpdated, allEntries.Count,
                totalTermsAdded, totalTermsUpdated, allTerms.Count,
                totalQuizzesAdded,
                totalLinksResolved, GlossaryTermBuilder.TermToEntrySlugMap.Count,
                totalPortsAdded, totalPortsUpdated, allPorts.Count,
                totalVoyagesAdded, totalVoyagesUpdated, allVoyages.Count,
                totalWaypointsAdded, totalWaypointsUpdated, totalWaypointsRemoved, allWaypoints.Count,
                totalLabsAdded, totalLabsUpdated, allLabs.Count);

            // ── Schedule deferred vector indexing for un-indexed entries ──
            // Use a single delayed Hangfire job instead of hundreds of immediate
            // per-entry jobs. This gives the Python service time to start up and
            // avoids flooding the Hangfire queue and logs on cold boot.
            try
            {
                var unindexedCount = await db.AtlasCodexEntries
                    .Where(e => e.Status == CodexStatus.Published)
                    .Where(e => e.LastIndexedAt == null || (e.UpdatedDate != null && e.LastIndexedAt < e.UpdatedDate))
                    .CountAsync(cancellationToken);

                if (unindexedCount > 0)
                {
                    var backgroundJobClient = scopedServices.GetRequiredService<Hangfire.IBackgroundJobClient>();
                    backgroundJobClient.Schedule<AtlasBatchIndexJob>(
                        job => job.IndexUnindexedEntriesAsync(CancellationToken.None),
                        TimeSpan.FromMinutes(5));
                    _logger.LogInformation(
                        "Atlas seed runner: scheduled batch vector indexing for {Count} un-indexed entries (5 min delay)",
                        unindexedCount);
                }
            }
            catch (Exception ex)
            {
                // Indexing is best-effort — don't block startup if Python/Qdrant is down.
                _logger.LogWarning(ex, "Atlas seed runner: failed to schedule vector indexing (non-fatal)");
            }
        }
        return true;
    }

    // ── Update helpers: return true if any field changed ───────────────

    private static bool UpdateCodexEntry(CodexEntry existing, CodexEntry seed)
    {
        bool changed = false;
        if (existing.Title != seed.Title) { existing.Title = seed.Title; changed = true; }
        if (existing.Subtitle != seed.Subtitle) { existing.Subtitle = seed.Subtitle; changed = true; }
        if (existing.Summary != seed.Summary) { existing.Summary = seed.Summary; changed = true; }
        if (existing.BodyMdx != seed.BodyMdx) { existing.BodyMdx = seed.BodyMdx; changed = true; }
        if (existing.Difficulty != seed.Difficulty) { existing.Difficulty = seed.Difficulty; changed = true; }
        if (existing.EstimatedMinutes != seed.EstimatedMinutes) { existing.EstimatedMinutes = seed.EstimatedMinutes; changed = true; }
        if (existing.VisualKind != seed.VisualKind) { existing.VisualKind = seed.VisualKind; changed = true; }
        if (existing.HeroImageUrl != seed.HeroImageUrl) { existing.HeroImageUrl = seed.HeroImageUrl; changed = true; }
        if (existing.HeroImageAttribution != seed.HeroImageAttribution) { existing.HeroImageAttribution = seed.HeroImageAttribution; changed = true; }
        if (existing.TagsJson != seed.TagsJson) { existing.TagsJson = seed.TagsJson; changed = true; }
        if (existing.PrerequisiteSlugsJson != seed.PrerequisiteSlugsJson) { existing.PrerequisiteSlugsJson = seed.PrerequisiteSlugsJson; changed = true; }
        if (existing.RelatedEntrySlugsJson != seed.RelatedEntrySlugsJson) { existing.RelatedEntrySlugsJson = seed.RelatedEntrySlugsJson; changed = true; }
        if (existing.BoatAnchorSpecsJson != seed.BoatAnchorSpecsJson) { existing.BoatAnchorSpecsJson = seed.BoatAnchorSpecsJson; changed = true; }
        if (existing.SourceCitationsJson != seed.SourceCitationsJson) { existing.SourceCitationsJson = seed.SourceCitationsJson; changed = true; }
        if (existing.PillarId != seed.PillarId) { existing.PillarId = seed.PillarId; changed = true; }
        if (existing.TopicId != seed.TopicId) { existing.TopicId = seed.TopicId; changed = true; }
        if (changed) existing.UpdatedDate = DateTime.UtcNow;
        return changed;
    }

    private static bool UpdateGlossaryTerm(GlossaryTerm existing, GlossaryTerm seed)
    {
        bool changed = false;
        if (existing.Term != seed.Term) { existing.Term = seed.Term; changed = true; }
        if (existing.Pronunciation != seed.Pronunciation) { existing.Pronunciation = seed.Pronunciation; changed = true; }
        if (existing.ShortDefinition != seed.ShortDefinition) { existing.ShortDefinition = seed.ShortDefinition; changed = true; }
        if (existing.LongDefinition != seed.LongDefinition) { existing.LongDefinition = seed.LongDefinition; changed = true; }
        if (existing.AliasesJson != seed.AliasesJson) { existing.AliasesJson = seed.AliasesJson; changed = true; }
        if (existing.Rarity != seed.Rarity) { existing.Rarity = seed.Rarity; changed = true; }
        if (existing.ImageUrl != seed.ImageUrl) { existing.ImageUrl = seed.ImageUrl; changed = true; }
        if (existing.PrimaryPillarId != seed.PrimaryPillarId) { existing.PrimaryPillarId = seed.PrimaryPillarId; changed = true; }
        if (changed) existing.UpdatedDate = DateTime.UtcNow;
        return changed;
    }

    private static bool UpdateHistoricalPort(HistoricalPort existing, HistoricalPort seed)
    {
        bool changed = false;
        if (existing.Name != seed.Name) { existing.Name = seed.Name; changed = true; }
        if (existing.Latitude != seed.Latitude) { existing.Latitude = seed.Latitude; changed = true; }
        if (existing.Longitude != seed.Longitude) { existing.Longitude = seed.Longitude; changed = true; }
        if (existing.EraStartYear != seed.EraStartYear) { existing.EraStartYear = seed.EraStartYear; changed = true; }
        if (existing.EraEndYear != seed.EraEndYear) { existing.EraEndYear = seed.EraEndYear; changed = true; }
        if (existing.Summary != seed.Summary) { existing.Summary = seed.Summary; changed = true; }
        if (existing.CulturalArtworkUrl != seed.CulturalArtworkUrl) { existing.CulturalArtworkUrl = seed.CulturalArtworkUrl; changed = true; }
        if (existing.CulturalArtworkAttribution != seed.CulturalArtworkAttribution) { existing.CulturalArtworkAttribution = seed.CulturalArtworkAttribution; changed = true; }
        return changed;
    }

    private static bool UpdateFamousVoyage(FamousVoyage existing, FamousVoyage seed)
    {
        bool changed = false;
        if (existing.Title != seed.Title) { existing.Title = seed.Title; changed = true; }
        if (existing.StartYear != seed.StartYear) { existing.StartYear = seed.StartYear; changed = true; }
        if (existing.EndYear != seed.EndYear) { existing.EndYear = seed.EndYear; changed = true; }
        if (existing.PersonName != seed.PersonName) { existing.PersonName = seed.PersonName; changed = true; }
        if (existing.VesselName != seed.VesselName) { existing.VesselName = seed.VesselName; changed = true; }
        if (existing.TrackGeoJson != seed.TrackGeoJson) { existing.TrackGeoJson = seed.TrackGeoJson; changed = true; }
        if (existing.Summary != seed.Summary) { existing.Summary = seed.Summary; changed = true; }
        if (existing.DistanceNauticalMiles != seed.DistanceNauticalMiles) { existing.DistanceNauticalMiles = seed.DistanceNauticalMiles; changed = true; }
        if (existing.CrewSize != seed.CrewSize) { existing.CrewSize = seed.CrewSize; changed = true; }
        if (existing.VesselType != seed.VesselType) { existing.VesselType = seed.VesselType; changed = true; }
        if (existing.VesselDescription != seed.VesselDescription) { existing.VesselDescription = seed.VesselDescription; changed = true; }
        return changed;
    }

    private static bool UpdateInteractiveLab(InteractiveLab existing, InteractiveLabSeedStub seed, int pillarId)
    {
        bool changed = false;
        if (existing.Title != seed.Title) { existing.Title = seed.Title; changed = true; }
        if (existing.Description != seed.Description) { existing.Description = seed.Description; changed = true; }
        if (existing.PillarId != pillarId) { existing.PillarId = pillarId; changed = true; }
        if (existing.Kind != seed.Kind) { existing.Kind = seed.Kind; changed = true; }
        if (existing.Difficulty != seed.Difficulty) { existing.Difficulty = seed.Difficulty; changed = true; }
        if (existing.EstimatedMinutes != seed.EstimatedMinutes) { existing.EstimatedMinutes = seed.EstimatedMinutes; changed = true; }
        if (existing.XpReward != seed.XpReward) { existing.XpReward = seed.XpReward; changed = true; }
        if (existing.XpReplayBonus != seed.XpReplayBonus) { existing.XpReplayBonus = seed.XpReplayBonus; changed = true; }
        if (existing.ConfigJson != seed.ConfigJson) { existing.ConfigJson = seed.ConfigJson; changed = true; }
        if (existing.Status != CodexStatus.Published) { existing.Status = CodexStatus.Published; changed = true; }
        if (changed) existing.UpdatedDate = DateTime.UtcNow;
        return changed;
    }

    private static void DetachAdded<T>(SailboatNexusContext db) where T : class
    {
        var tracked = db.ChangeTracker.Entries<T>()
            .FirstOrDefault(e => e.State == EntityState.Added);
        if (tracked != null) tracked.State = EntityState.Detached;
    }
}
