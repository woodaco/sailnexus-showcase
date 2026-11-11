using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic.Sub;

public sealed class ClusterLineageAssigner : IClusterLineageAssigner
{
    /// <summary>
    /// Minimum Jaccard overlap between a new cluster's BoatListing set and a
    /// prior cluster's set for the new cluster to inherit the prior's
    /// ClusterKey. Picked at 0.4 because below that the clusters are too
    /// different to be the "same" segment, but the threshold is a single
    /// adjustable knob.
    /// </summary>
    public const double LineageJaccardThreshold = 0.4;

    private readonly SailboatNexusContext _context;
    private readonly ILogger<ClusterLineageAssigner> _logger;

    public ClusterLineageAssigner(
        SailboatNexusContext context,
        ILogger<ClusterLineageAssigner> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task AssignLineageAsync(
        int newAnalysisResultId,
        CancellationToken cancellationToken = default)
    {
        var newClusters = await _context.SemanticClusters
            .Where(c => c.SemanticAnalysisResultId == newAnalysisResultId)
            .Include(c => c.Items)
            .ToListAsync(cancellationToken);

        if (newClusters.Count == 0)
        {
            _logger.LogInformation(
                "ClusterLineageAssigner: analysis {AnalysisId} has no clusters; nothing to assign",
                newAnalysisResultId);
            return;
        }

        // The "previous active" is the one this run will displace. Reading
        // BEFORE the promote call means we see the row we're about to demote.
        var previousActive = await _context.SemanticAnalysisResults
            .Where(r => r.IsActiveAnalysis
                && r.AnalysisType == Models.SemanticIntelligence.SemanticAnalysisType.Clustering
                && r.Id != newAnalysisResultId)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        Dictionary<string, ClusterMemberSet> priorByKey = new(StringComparer.Ordinal);
        if (previousActive is not null)
        {
            var priorClusters = await _context.SemanticClusters
                .Where(c => c.SemanticAnalysisResultId == previousActive.Id)
                .Select(c => new
                {
                    c.ClusterKey,
                    c.LineageOriginAnalysisId,
                    BoatIds = c.Items
                        .Where(i => i.BoatListingId != null)
                        .Select(i => i.BoatListingId!.Value)
                        .ToList(),
                })
                .ToListAsync(cancellationToken);

            foreach (var p in priorClusters)
            {
                if (string.IsNullOrWhiteSpace(p.ClusterKey)) continue;
                priorByKey[p.ClusterKey] = new ClusterMemberSet(
                    p.ClusterKey,
                    p.LineageOriginAnalysisId ?? previousActive.Id,
                    new HashSet<int>(p.BoatIds));
            }
        }

        var assignedKeys = new HashSet<string>(StringComparer.Ordinal);

        // Greedy match: for each new cluster, pick the prior cluster with the
        // highest Jaccard overlap whose key hasn't already been claimed. Each
        // prior key can be inherited by exactly one new cluster (the strongest
        // match). Ties broken by larger overlap; if still tied, by lexically
        // smaller prior key for determinism.
        var candidatePairs = new List<(SemanticCluster NewCluster, HashSet<int> NewSet, string PriorKey, double Jaccard, int OriginAnalysisId)>();
        foreach (var newCluster in newClusters)
        {
            var newSet = new HashSet<int>(newCluster.Items
                .Where(i => i.BoatListingId.HasValue)
                .Select(i => i.BoatListingId!.Value));
            if (newSet.Count == 0) continue;

            foreach (var prior in priorByKey.Values)
            {
                if (prior.BoatIds.Count == 0) continue;
                var jaccard = ComputeJaccard(newSet, prior.BoatIds);
                if (jaccard < LineageJaccardThreshold) continue;
                candidatePairs.Add((newCluster, newSet, prior.Key, jaccard, prior.OriginAnalysisId));
            }
        }

        var ordered = candidatePairs
            .OrderByDescending(p => p.Jaccard)
            .ThenBy(p => p.PriorKey, StringComparer.Ordinal)
            .ToList();

        var clustersWithInheritedKey = new HashSet<int>();
        foreach (var pair in ordered)
        {
            if (clustersWithInheritedKey.Contains(pair.NewCluster.Id)) continue;
            if (assignedKeys.Contains(pair.PriorKey)) continue;

            pair.NewCluster.ClusterKey = pair.PriorKey;
            pair.NewCluster.ParentClusterKey = pair.PriorKey;
            pair.NewCluster.LineageOriginAnalysisId = pair.OriginAnalysisId;
            assignedKeys.Add(pair.PriorKey);
            clustersWithInheritedKey.Add(pair.NewCluster.Id);
        }

        // Born-new clusters: assign a fresh deterministic key derived from
        // (algorithm + label + analysisId + cluster sequence). Sequence guards
        // against collisions when multiple new clusters share a label.
        var bornSequence = 0;
        foreach (var cluster in newClusters)
        {
            if (clustersWithInheritedKey.Contains(cluster.Id)) continue;
            bornSequence++;

            var key = ClusterKeyFactory.NewKey(
                cluster.AlgorithmUsed,
                cluster.Label,
                newAnalysisResultId,
                bornSequence);

            // Collision avoidance against keys inherited by other clusters
            // in this same analysis.
            var unique = key;
            var suffix = 2;
            while (assignedKeys.Contains(unique))
            {
                unique = $"{key}-{suffix++}";
            }

            cluster.ClusterKey = unique;
            cluster.ParentClusterKey = null;
            cluster.LineageOriginAnalysisId = newAnalysisResultId;
            assignedKeys.Add(unique);
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "ClusterLineageAssigner: analysis {AnalysisId} → {Inherited}/{Total} inherited keys, {Born} born-new",
            newAnalysisResultId,
            clustersWithInheritedKey.Count,
            newClusters.Count,
            newClusters.Count - clustersWithInheritedKey.Count);
    }

    private static double ComputeJaccard(HashSet<int> a, HashSet<int> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0.0;
        var intersect = 0;
        var smaller = a.Count < b.Count ? a : b;
        var larger = a.Count < b.Count ? b : a;
        foreach (var x in smaller)
        {
            if (larger.Contains(x)) intersect++;
        }
        var union = a.Count + b.Count - intersect;
        return union == 0 ? 0.0 : (double)intersect / union;
    }

    private readonly record struct ClusterMemberSet(string Key, int OriginAnalysisId, HashSet<int> BoatIds);
}

/// <summary>
/// Deterministic ClusterKey slugs: lowercase, dashes, alphanumeric.
/// </summary>
internal static class ClusterKeyFactory
{
    public static string NewKey(string algorithm, string label, int analysisId, int sequence)
    {
        var slug = Slugify(string.IsNullOrWhiteSpace(label) ? algorithm : label);
        if (string.IsNullOrWhiteSpace(slug)) slug = "cluster";
        // Truncate to leave room for analysisId + sequence suffix.
        if (slug.Length > 50) slug = slug[..50].TrimEnd('-');
        return string.Create(CultureInfo.InvariantCulture, $"{slug}-a{analysisId}-{sequence:D3}");
    }

    public static string Slugify(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        var lastDash = false;
        foreach (var rawCh in input.Normalize(NormalizationForm.FormKD))
        {
            var ch = char.ToLowerInvariant(rawCh);
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }
        }
        var s = sb.ToString();
        return s.Trim('-');
    }
}
