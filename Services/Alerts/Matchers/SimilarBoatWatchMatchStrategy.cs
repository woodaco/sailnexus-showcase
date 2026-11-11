using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Semantic;
using SailNexus.Services.Users;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// SimilarBoatWatch strategy — delegates to the semantic recommendation client
/// to decide whether a newly-created or updated listing falls within the
/// similarity neighborhood of the subscription's seed (a single boat, the
/// user's favorites, or a semantic cluster).
///
/// Pro-gated: subscriptions owned by users who have let their Pro tier lapse
/// are auto-deactivated at match time (<c>IsActive = false</c> + audit row)
/// so lapsed users don't silently continue to receive gated content.
/// </summary>
public sealed class SimilarBoatWatchMatchStrategy : IAlertMatchStrategy
{
    private readonly SailboatNexusContext _context;
    // T-0688: split ISemanticRecommendationClient — strategy only calls
    // BatchSimilarSearchAsync, which now lives on ISemanticSearchClient.
    private readonly ISemanticSearchClient _semanticSearch;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<SimilarBoatWatchMatchStrategy> _logger;

    // Cap how many semantic queries we fire per single event. The semantic
    // service is expensive; a single event producing thousands of subs per
    // boat would DoS it. Real-world numbers are far lower, but the cap stays
    // as a safety net.
    private const int MaxSubscriptionsPerEvent = 200;

    public SimilarBoatWatchMatchStrategy(
        SailboatNexusContext context,
        ISemanticSearchClient semanticSearch,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<SimilarBoatWatchMatchStrategy> logger)
    {
        _context = context;
        _semanticSearch = semanticSearch;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.SimilarBoatWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        // SimilarBoatWatch only reacts to listings becoming visible/updated.
        if (evt.EventType != CatalogEventType.ListingCreated
            && evt.EventType != CatalogEventType.ListingUpdated)
            return Array.Empty<NotificationEvent>();
        if (!evt.BoatListingId.HasValue) return Array.Empty<NotificationEvent>();

        var newBoatId = evt.BoatListingId.Value;
        var newBoat = await _context.BoatListings
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == newBoatId && b.IsActive && !b.IsDeleted, cancellationToken);
        if (newBoat is null) return Array.Empty<NotificationEvent>();

        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.SimilarBoatWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .Take(MaxSubscriptionsPerEvent)
            .ToListAsync(cancellationToken);

        if (candidateSubs.Count == 0) return Array.Empty<NotificationEvent>();

        var result = new List<NotificationEvent>();
        foreach (var sub in candidateSubs)
        {
            if (cancellationToken.IsCancellationRequested) break;

            // Pro gate — self-heal by deactivating the subscription if the
            // user's Pro tier has lapsed. Log an audit row so the user can
            // see WHY alerts stopped.
            var canUseAI = await _subscriptionEnforcement.CanUseAIFeaturesAsync(sub.UserId);
            if (!canUseAI)
            {
                await AutoDeactivatePro(sub, reason: "pro_subscription_lapsed", cancellationToken);
                continue;
            }

            var criteria = CriteriaSerializer.DeserializeSimilarBoatWatch(sub.CriteriaJson);
            if (criteria is null || criteria.Seed is null)
            {
                _logger.LogWarning("SimilarBoatWatch {SubId} has malformed CriteriaJson — skipping", sub.Id);
                continue;
            }

            // Don't fire on the seed boat itself or on explicitly-excluded boats.
            if (IsExcluded(criteria, newBoat.Id)) continue;

            var similarity = await ComputeSimilarityAsync(criteria, newBoat, sub, cancellationToken);
            if (!similarity.HasValue || similarity.Value < criteria.SimilarityThreshold) continue;

            var severity = similarity.Value >= 0.85m
                ? NotificationSeverity.Notable
                : NotificationSeverity.Info;

            var seedLabel = DescribeSeed(criteria.Seed);
            var title = $"Similar to {seedLabel}: {newBoat.Title}";
            var body = $"Found a {(similarity.Value * 100m):N0}% match to {seedLabel}.";
            var payload = MatcherHelpers.BuildBoatPayload(newBoat, new Dictionary<string, object?>
            {
                ["similarityScore"] = similarity.Value,
                ["seed"] = seedLabel,
                ["threshold"] = criteria.SimilarityThreshold
            });

            result.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: severity,
                title: title,
                body: body,
                payloadJson: payload,
                primaryBoatId: newBoat.Id,
                matchScore: similarity.Value));
        }

        return result;
    }

    /// <summary>
    /// "Does the new boat fall inside the seed's similarity neighborhood?"
    /// Implemented as: run a batch similarity query using the seed's text,
    /// then check whether the new boat appears in the top-N results above the
    /// threshold. This inversion (query from the seed, not the new boat)
    /// means one API call per subscription instead of one per boat — important
    /// for FavoritesSeed where a single subscription has many seed boats.
    /// </summary>
    private async Task<decimal?> ComputeSimilarityAsync(
        SimilarBoatWatchCriteria criteria,
        BoatListing newBoat,
        AlertSubscription subscription,
        CancellationToken cancellationToken)
    {
        var seedBoats = await ResolveSeedBoatsAsync(criteria.Seed, subscription, cancellationToken);
        if (seedBoats.Count == 0) return null;

        if (subscription.SeedStatus == SeedStatusPending)
        {
            subscription.SeedStatus = null;
            subscription.UpdatedAt = DateTime.UtcNow;
        }

        var queries = seedBoats
            .Select(b => new PythonBatchSimilarQuery
            {
                QueryText = BuildBoatQueryText(b),
                Limit = Math.Max(10, criteria.MaxMatchesPerEvent)
            })
            .ToList();

        List<PythonBatchSimilarResult> batchResult;
        try
        {
            batchResult = await _semanticSearch.BatchSimilarSearchAsync(queries, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Semantic batch similarity failed for SimilarBoatWatch");
            return null;
        }

        // Take the best similarity across all seed boats — any seed matching
        // above threshold is enough to fire the alert.
        decimal bestScore = 0m;
        foreach (var r in batchResult)
        {
            if (!r.Success) continue;
            var hit = r.Results.FirstOrDefault(x => x.BoatId == newBoat.Id);
            if (hit is null) continue;
            if (hit.SimilarityScore > bestScore) bestScore = hit.SimilarityScore;
        }

        return bestScore > 0m ? bestScore : null;
    }

    private async Task<List<BoatListing>> ResolveSeedBoatsAsync(
        SimilarBoatSeed seed,
        AlertSubscription subscription,
        CancellationToken cancellationToken)
    {
        switch (seed)
        {
            case SingleBoatSeed single:
                {
                    var b = await _context.BoatListings.FirstOrDefaultAsync(x => x.Id == single.BoatListingId, cancellationToken);
                    return b is null ? new List<BoatListing>() : new List<BoatListing> { b };
                }
            case FavoritesSeed:
                {
                    var favoriteBoatIds = await _context.UserFavorites
                        .Where(f => f.UserId == subscription.UserId)
                        .Select(f => f.BoatListingId)
                        .ToListAsync(cancellationToken);
                    if (favoriteBoatIds.Count == 0) return new List<BoatListing>();
                    return await _context.BoatListings
                        .Where(b => favoriteBoatIds.Contains(b.Id))
                        .ToListAsync(cancellationToken);
                }
            case ClusterSeed cluster:
                {
                    return await ResolveClusterSeedBoatsAsync(cluster, subscription, cancellationToken);
                }
            default:
                return new List<BoatListing>();
        }
    }

    /// <summary>
    /// Resolves the representative boats for a <see cref="ClusterSeed"/>.
    ///
    /// Cluster membership is persisted as <c>SemanticClusterItem</c> rows
    /// joined to <c>BoatListings</c> by <c>BoatListingId</c>. We prefer items
    /// flagged <c>IsRepresentative</c>, then fall back to the highest-similarity
    /// members — capped at <see cref="MaxClusterSeedBoats"/> so one giant
    /// cluster doesn't DoS the semantic service.
    ///
    /// If the cluster row has not yet been computed (the clustering job
    /// typically runs on a schedule), we mark the subscription's
    /// <see cref="AlertSubscription.SeedStatus"/> as <c>"seed-pending"</c> so
    /// the UI can render a "Seed pending" badge and the user understands
    /// exactly why no matches are firing. The audit trail records this as
    /// <c>"seed_pending"</c> the first time we observe it per subscription.
    /// </summary>
    private async Task<List<BoatListing>> ResolveClusterSeedBoatsAsync(
        ClusterSeed clusterSeed,
        AlertSubscription subscription,
        CancellationToken cancellationToken)
    {
        var cluster = await _context.SemanticClusters
            .AsNoTracking()
            .Where(c => c.Id == clusterSeed.SemanticClusterId)
            .FirstOrDefaultAsync(cancellationToken);

        if (cluster is null)
        {
            await MarkSeedPendingAsync(subscription, clusterSeed.SemanticClusterId,
                reason: "cluster_not_yet_computed", cancellationToken);
            return new List<BoatListing>();
        }

        // Prefer representative items; fall back to highest-similarity members.
        var candidateItems = await _context.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.SemanticClusterId == cluster.Id && i.BoatListingId != null)
            .OrderByDescending(i => i.IsRepresentative)
            .ThenByDescending(i => i.SimilarityScore)
            .Take(MaxClusterSeedBoats)
            .Select(i => i.BoatListingId!.Value)
            .ToListAsync(cancellationToken);

        if (candidateItems.Count == 0)
        {
            // Cluster row exists but has no boat-linked items yet (e.g. clustering
            // finished on external items only). Still a "seed pending" condition
            // from the user's perspective.
            await MarkSeedPendingAsync(subscription, clusterSeed.SemanticClusterId,
                reason: "cluster_has_no_boat_items", cancellationToken);
            return new List<BoatListing>();
        }

        var boats = await _context.BoatListings
            .Where(b => candidateItems.Contains(b.Id) && b.IsActive && !b.IsDeleted)
            .ToListAsync(cancellationToken);

        _logger.LogDebug(
            "Resolved {BoatCount} seed boats from cluster #{ClusterRowId} (ClusterId={ClusterId}, Coherence={Coherence}) for subscription {SubId}",
            boats.Count, cluster.Id, cluster.ClusterId, cluster.CoherenceScore, subscription.Id);

        return boats;
    }

    /// <summary>
    /// Upper bound on seed boats loaded from a single cluster. Bigger clusters
    /// get truncated to the most-representative handful to bound the semantic
    /// batch query cost.
    /// </summary>
    private const int MaxClusterSeedBoats = 8;

    /// <summary>
    /// Canonical <see cref="AlertSubscription.SeedStatus"/> marker written when
    /// a matcher cannot evaluate the subscription because a pre-requisite
    /// (a semantic cluster, most commonly) has not yet been computed.
    /// </summary>
    internal const string SeedStatusPending = "seed-pending";

    /// <summary>
    /// Mark the subscription with <c>SeedStatus = "seed-pending"</c> so the UI
    /// surfaces a "Seed pending" badge, and write an audit row the first time
    /// we observe the condition per subscription. Intentionally does NOT call
    /// SaveChangesAsync — the matcher host commits the whole batch in a single
    /// transaction at the end of its drain.
    /// </summary>
    private Task MarkSeedPendingAsync(
        AlertSubscription subscription,
        int clusterId,
        string reason,
        CancellationToken cancellationToken)
    {
        var alreadyPending = subscription.SeedStatus == SeedStatusPending;

        subscription.SeedStatus = SeedStatusPending;
        subscription.UpdatedAt = DateTime.UtcNow;

        if (!alreadyPending)
        {
            _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
            {
                AlertSubscriptionId = subscription.Id,
                ChangedAt = DateTime.UtcNow,
                ChangeType = "seed_pending",
                Reason = reason
            });

            _logger.LogInformation(
                "ClusterSeed {ClusterId} not yet resolvable for alert {AlertId} — marked seed-pending (reason: {Reason})",
                clusterId, subscription.Id, reason);
        }

        return Task.CompletedTask;
    }

    private bool IsExcluded(SimilarBoatWatchCriteria criteria, int boatId)
    {
        if (criteria.ExcludeBoatIds is { Count: > 0 } && criteria.ExcludeBoatIds.Contains(boatId))
            return true;
        if (criteria.Seed is SingleBoatSeed s && s.BoatListingId == boatId)
            return true;
        return false;
    }

    private static string DescribeSeed(SimilarBoatSeed seed) => seed switch
    {
        SingleBoatSeed s => $"boat #{s.BoatListingId}",
        FavoritesSeed => "your favorites",
        ClusterSeed c => $"cluster #{c.SemanticClusterId}",
        _ => "your seed"
    };

    /// <summary>
    /// Copy of the helper used by the legacy AlertManager
    /// (<c>BuildBoatQueryTextForAlert</c>) — stays in sync with whatever the
    /// semantic service expects.
    /// </summary>
    private static string BuildBoatQueryText(BoatListing boat)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(boat.Make)) parts.Add(boat.Make);
        if (!string.IsNullOrEmpty(boat.Model)) parts.Add(boat.Model);
        if (boat.Year.HasValue) parts.Add(boat.Year.Value.ToString());
        if (!string.IsNullOrEmpty(boat.BoatType)) parts.Add(boat.BoatType);
        if (boat.LengthOverall.HasValue) parts.Add($"{boat.LengthOverall}ft");
        if (!string.IsNullOrEmpty(boat.HullMaterial)) parts.Add(boat.HullMaterial);
        if (!string.IsNullOrEmpty(boat.Condition)) parts.Add(boat.Condition);
        if (!string.IsNullOrEmpty(boat.Description))
        {
            parts.Add(boat.Description.Length > 200 ? boat.Description[..200] : boat.Description);
        }
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Stage an auto-deactivation on the tracked subscription + insert an audit
    /// row. Intentionally does NOT call SaveChangesAsync — the matcher host
    /// commits the whole batch in a single transaction at the end of its drain.
    /// Mid-loop saves would create partial commits and break idempotency.
    /// </summary>
    private Task AutoDeactivatePro(AlertSubscription sub, string reason, CancellationToken cancellationToken)
    {
        sub.IsActive = false;
        sub.UpdatedAt = DateTime.UtcNow;

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangeType = "auto_deactivated",
            Reason = reason
        });

        _logger.LogInformation("Auto-deactivated SimilarBoatWatch {SubId} for user {UserId} — reason: {Reason}",
            sub.Id, sub.UserId, reason);
        return Task.CompletedTask;
    }
}
