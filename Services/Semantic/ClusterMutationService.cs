using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Clusters;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;

namespace SailNexus.Services.Semantic.Sub;

public sealed class ClusterMutationService : IClusterMutationService
{
    private readonly SailboatNexusContext _context;
    private readonly IClusterAdminService _read;
    private readonly Repositories.Abstract.ISemanticAnalysisRepository _analysisRepo;
    private readonly Python.IPythonClusterOpsClient? _pythonOps;
    private readonly ISemanticBroadcaster? _broadcaster;
    private readonly ILogger<ClusterMutationService> _logger;

    public ClusterMutationService(
        SailboatNexusContext context,
        IClusterAdminService read,
        Repositories.Abstract.ISemanticAnalysisRepository analysisRepo,
        ILogger<ClusterMutationService> logger,
        Python.IPythonClusterOpsClient? pythonOps = null,
        ISemanticBroadcaster? broadcaster = null)
    {
        _context = context;
        _read = read;
        _analysisRepo = analysisRepo;
        _pythonOps = pythonOps;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<ClusterDetailDto?> RelabelAsync(
        string clusterKey,
        RelabelRequest request,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Label))
        {
            throw new ArgumentException("Label cannot be empty", nameof(request));
        }

        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        // Relabel touches the cluster row + writes one audit row. SaveChangesAsync
        // already wraps both writes in a single DB transaction (and the in-memory
        // provider used by unit tests does not support explicit transactions),
        // so an explicit BeginTransactionAsync here adds no atomicity. Multi-row
        // mutations may need explicit transactions and SQLite-backed
        // integration tests.
        var cluster = await _context.SemanticClusters
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        var before = new
        {
            cluster.Label,
            cluster.Description,
            cluster.KeyThemes,
        };

        cluster.Label = request.Label.Trim();
        cluster.Description = request.Description;
        cluster.KeyThemes = request.KeyThemes;

        var audit = new ClusterOperationAudit
        {
            Operation = "relabel",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = clusterKey,
            ClusterKeyAfter = clusterKey,
            ItemsAffected = cluster.Size,
            PayloadJson = JsonSerializer.Serialize(new
            {
                before,
                after = new
                {
                    cluster.Label,
                    cluster.Description,
                    cluster.KeyThemes,
                },
            }),
        };
        _context.ClusterOperationAudits.Add(audit);

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Cluster {ClusterKey} (analysis {AnalysisId}) relabeled by {User} → {Label}",
            clusterKey, analysisId, actorUserId, cluster.Label);

        if (_broadcaster is not null)
        {
            try
            {
                await _broadcaster.BroadcastClusterChangedAsync(clusterKey, "relabel", actorUserId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ClusterChanged broadcast failed for {ClusterKey}", clusterKey);
            }
        }

        return await _read.GetClusterByKeyAsync(clusterKey, analysisId, ct);
    }

    private async Task<int?> GetActiveAnalysisIdAsync(CancellationToken ct)
    {
        return await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.IsActiveAnalysis && r.AnalysisType == SemanticAnalysisType.Clustering)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> ActivateAnalysisAsync(
        int analysisResultId,
        string actorUserId,
        CancellationToken ct = default)
    {
        var target = await _context.SemanticAnalysisResults
            .FirstOrDefaultAsync(r => r.Id == analysisResultId, ct);
        if (target is null) return false;
        if (target.AnalysisType != SemanticAnalysisType.Clustering)
        {
            throw new InvalidOperationException(
                $"Analysis {analysisResultId} is {target.AnalysisType}, not Clustering");
        }
        if (target.IsActiveAnalysis)
        {
            // Already active — no-op, but log so we don't lose the audit trail.
            _context.ClusterOperationAudits.Add(new ClusterOperationAudit
            {
                Operation = "activate",
                ActorUserId = actorUserId,
                AnalysisResultId = analysisResultId,
                ItemsAffected = 0,
                PayloadJson = JsonSerializer.Serialize(new { alreadyActive = true }),
            });
            await _context.SaveChangesAsync(ct);
            return true;
        }

        await _analysisRepo.PromoteToActiveAnalysisAsync(analysisResultId, ct);

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "activate",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisResultId,
            ItemsAffected = await _context.SemanticClusters
                .Where(c => c.SemanticAnalysisResultId == analysisResultId)
                .CountAsync(ct),
            PayloadJson = JsonSerializer.Serialize(new { previousActiveDemoted = true }),
        });
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Analysis {AnalysisId} promoted to active by {User}",
            analysisResultId, actorUserId);
        return true;
    }

    public async Task<bool> DiscardAnalysisAsync(
        int analysisResultId,
        string actorUserId,
        CancellationToken ct = default)
    {
        var target = await _context.SemanticAnalysisResults
            .FirstOrDefaultAsync(r => r.Id == analysisResultId, ct);
        if (target is null) return false;
        if (target.IsActiveAnalysis)
        {
            throw new InvalidOperationException(
                "Cannot discard the active analysis. Activate another analysis first.");
        }

        var clusterCount = await _context.SemanticClusters
            .Where(c => c.SemanticAnalysisResultId == analysisResultId)
            .CountAsync(ct);

        // Cascade rules drop SemanticClusters → SemanticClusterItems automatically.
        _context.SemanticAnalysisResults.Remove(target);

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "discard",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisResultId,
            ItemsAffected = clusterCount,
            PayloadJson = JsonSerializer.Serialize(new { clustersDeleted = clusterCount }),
        });

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Analysis {AnalysisId} discarded by {User} ({Count} clusters deleted)",
            analysisResultId, actorUserId, clusterCount);
        return true;
    }

    public async Task<AnalysisDiffDto?> CompareAnalysesAsync(
        int fromAnalysisId,
        int toAnalysisId,
        CancellationToken ct = default)
    {
        var fromExists = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .AnyAsync(r => r.Id == fromAnalysisId, ct);
        var toExists = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .AnyAsync(r => r.Id == toAnalysisId, ct);
        if (!fromExists || !toExists) return null;

        var fromRows = await LoadClustersForCompareAsync(fromAnalysisId, ct);
        var toRows = await LoadClustersForCompareAsync(toAnalysisId, ct);

        var fromByKey = fromRows
            .Where(r => !string.IsNullOrEmpty(r.Key))
            .ToDictionary(r => r.Key, r => r);
        var toByKey = toRows
            .Where(r => !string.IsNullOrEmpty(r.Key))
            .ToDictionary(r => r.Key, r => r);

        var born = toRows
            .Where(r => !string.IsNullOrEmpty(r.Key) && !fromByKey.ContainsKey(r.Key))
            .Select(r => MapSummary(r))
            .ToList();

        var died = fromRows
            .Where(r => !string.IsNullOrEmpty(r.Key) && !toByKey.ContainsKey(r.Key))
            .Select(r => MapSummary(r))
            .ToList();

        var survived = new List<SurvivedClusterDto>();
        foreach (var (key, toRow) in toByKey)
        {
            if (!fromByKey.TryGetValue(key, out var fromRow)) continue;
            survived.Add(new SurvivedClusterDto(
                Key: key,
                Label: toRow.Label,
                SizeBefore: fromRow.Size,
                SizeAfter: toRow.Size,
                SizeDelta: toRow.Size - fromRow.Size,
                CoherenceBefore: fromRow.Coherence,
                CoherenceAfter: toRow.Coherence,
                CoherenceDelta: toRow.Coherence - fromRow.Coherence));
        }

        return new AnalysisDiffDto(
            fromAnalysisId,
            toAnalysisId,
            Born: born,
            Died: died,
            Survived: survived
                .OrderByDescending(s => Math.Abs(s.SizeDelta))
                .ToList());
    }

    private async Task<List<CompareRow>> LoadClustersForCompareAsync(int analysisId, CancellationToken ct)
    {
        return await _context.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == analysisId)
            .Select(c => new CompareRow(
                c.ClusterKey, c.Label, c.Size, c.CoherenceScore, c.SilhouetteScore,
                c.AlgorithmUsed, c.CentroidPriceP50, c.MarketCategory,
                c.ParentClusterKey, c.IsOutlier, c.SemanticAnalysisResultId))
            .ToListAsync(ct);
    }

    private static ClusterSummaryDto MapSummary(CompareRow r) => new(
        r.Key, r.Label, r.Size, r.Coherence, r.Silhouette, r.AlgorithmUsed,
        r.PriceP50, r.MarketCategory, r.ParentKey, r.IsOutlier, r.AnalysisId);

    private readonly record struct CompareRow(
        string Key, string Label, int Size, decimal Coherence, decimal? Silhouette,
        string? AlgorithmUsed, decimal? PriceP50, string? MarketCategory,
        string? ParentKey, bool IsOutlier, int AnalysisId);

    // ─── Merge / move-items / mark-outlier ────────────────────────────

    public async Task<ClusterDetailDto?> MergeAsync(
        string sourceKey,
        string targetKey,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        if (string.Equals(sourceKey, targetKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("source and target must differ");
        }

        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var source = await _context.SemanticClusters
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == sourceKey, ct);
        var target = await _context.SemanticClusters
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == targetKey, ct);
        if (source is null || target is null) return null;

        var moved = await _context.SemanticClusterItems
            .Where(i => i.SemanticClusterId == source.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SemanticClusterId, target.Id), ct);

        target.Size = await _context.SemanticClusterItems
            .Where(i => i.SemanticClusterId == target.Id)
            .CountAsync(ct);

        // Delete the now-empty source. Audit captures the deletion + the new
        // home for its members.
        _context.SemanticClusters.Remove(source);

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "merge",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = sourceKey,
            ClusterKeyAfter = targetKey,
            ItemsAffected = moved,
            PayloadJson = JsonSerializer.Serialize(new
            {
                sourceKey,
                targetKey,
                movedCount = moved,
                targetSizeAfter = target.Size,
            }),
        });

        await _context.SaveChangesAsync(ct);

        if (_broadcaster is not null)
        {
            try
            {
                await _broadcaster.BroadcastClusterChangedAsync(targetKey, "merge", actorUserId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "merge broadcast failed for {TargetKey}", targetKey);
            }
        }

        _logger.LogInformation(
            "Cluster merge: {Source} → {Target} by {User} ({Moved} items)",
            sourceKey, targetKey, actorUserId, moved);

        return await _read.GetClusterByKeyAsync(targetKey, analysisId, ct);
    }

    public async Task<MoveItemsResult?> MoveItemsAsync(
        string sourceKey,
        MoveItemsRequest request,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        if (request.ItemIds is null || request.ItemIds.Count == 0)
        {
            throw new ArgumentException("itemIds is required");
        }
        if (string.Equals(sourceKey, request.TargetClusterKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("source and target must differ");
        }

        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var clusters = await _context.SemanticClusters
            .Where(c => c.SemanticAnalysisResultId == analysisId
                && (c.ClusterKey == sourceKey || c.ClusterKey == request.TargetClusterKey))
            .ToListAsync(ct);
        var source = clusters.FirstOrDefault(c => c.ClusterKey == sourceKey);
        var target = clusters.FirstOrDefault(c => c.ClusterKey == request.TargetClusterKey);
        if (source is null || target is null) return null;

        // Only move items that actually belong to the source cluster — guards
        // against stale client state trying to move stuff that already moved.
        var validIds = await _context.SemanticClusterItems
            .Where(i => i.SemanticClusterId == source.Id && request.ItemIds.Contains(i.Id))
            .Select(i => i.Id)
            .ToListAsync(ct);

        if (validIds.Count == 0)
        {
            return new MoveItemsResult(sourceKey, request.TargetClusterKey, 0, source.Size, target.Size);
        }

        var moved = await _context.SemanticClusterItems
            .Where(i => validIds.Contains(i.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.SemanticClusterId, target.Id), ct);

        source.Size = await _context.SemanticClusterItems
            .Where(i => i.SemanticClusterId == source.Id)
            .CountAsync(ct);
        target.Size = await _context.SemanticClusterItems
            .Where(i => i.SemanticClusterId == target.Id)
            .CountAsync(ct);

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "move",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = sourceKey,
            ClusterKeyAfter = request.TargetClusterKey,
            ItemsAffected = moved,
            PayloadJson = JsonSerializer.Serialize(new
            {
                sourceKey,
                targetKey = request.TargetClusterKey,
                requestedItemIds = request.ItemIds,
                actuallyMoved = moved,
                sourceSizeAfter = source.Size,
                targetSizeAfter = target.Size,
            }),
        });

        await _context.SaveChangesAsync(ct);

        if (_broadcaster is not null)
        {
            try
            {
                await _broadcaster.BroadcastClusterChangedAsync(sourceKey, "move", actorUserId, ct);
                await _broadcaster.BroadcastClusterChangedAsync(request.TargetClusterKey, "move", actorUserId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "move broadcast failed");
            }
        }

        return new MoveItemsResult(sourceKey, request.TargetClusterKey, moved, source.Size, target.Size);
    }

    public async Task<SplitResult?> SplitAsync(
        string clusterKey,
        SplitRequest request,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        if (_pythonOps is null)
        {
            throw new InvalidOperationException(
                "Cluster split requires the Python cluster ops client; service is not registered.");
        }
        if (request.K < 2)
        {
            throw new ArgumentException("k must be >= 2");
        }

        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var source = await _context.SemanticClusters
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (source is null) return null;

        var members = await _context.SemanticClusterItems
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == source.Id && !i.IsOutlier)
            .ToListAsync(ct);
        if (members.Count <= request.K)
        {
            throw new ArgumentException(
                $"k={request.K} must be < non-outlier member count {members.Count}");
        }

        var payload = members
            .Select(i => new Python.ClusterMemberPayload(
                ItemId: i.Id.ToString(),
                Title: !string.IsNullOrWhiteSpace(i.ItemTitle)
                    ? i.ItemTitle
                    : i.BoatListing != null
                        ? $"{i.BoatListing.Year} {i.BoatListing.Make} {i.BoatListing.Model}".Trim()
                        : null,
                Make: i.BoatListing?.Make,
                Model: i.BoatListing?.Model,
                Year: i.BoatListing?.Year,
                Price: i.BoatListing?.Price,
                Length: i.BoatListing?.LengthOverall,
                Description: i.BoatListing?.Description))
            .ToList();

        var splitResult = await _pythonOps.SplitAsync(
            clusterKey: clusterKey,
            members: payload,
            algorithm: request.Algorithm,
            k: request.K,
            randomSeed: request.RandomSeed,
            ct: ct);
        if (splitResult is null)
        {
            throw new InvalidOperationException(
                "Python split call returned no result (service unavailable or error response).");
        }

        // Build itemId -> subIndex + similarity map for fast lookup.
        var assignment = splitResult.Assignments.ToDictionary(
            a => int.TryParse(a.ItemId, out var id) ? id : 0,
            a => (a.SubIndex, Similarity: (decimal)Math.Clamp(a.SimilarityToCentroid, 0.0, 1.0)));

        // Create K new cluster rows. Inherit lineage from the source so
        // their parent + origin-analysis chain stays intact across the
        // split — the user sees these as "born from clusterKey".
        var newClusters = new List<SemanticCluster>(splitResult.K);
        for (var subIndex = 0; subIndex < splitResult.K; subIndex++)
        {
            var summary = splitResult.CentroidSummaries.ElementAtOrDefault(subIndex);
            var label = $"{source.Label} — split {subIndex + 1}";
            var newCluster = new SemanticCluster
            {
                SemanticAnalysisResultId = source.SemanticAnalysisResultId,
                ClusterId = $"split-{source.ClusterId}-{subIndex}",
                Label = label,
                Description = $"Sub-cluster {subIndex + 1} of {splitResult.K} from {source.ClusterKey} (algorithm: {splitResult.AlgorithmUsed})",
                Size = summary?.Size ?? 0,
                CoherenceScore = source.CoherenceScore,
                AlgorithmUsed = splitResult.AlgorithmUsed,
                ClusterKey = $"{source.ClusterKey}-s{subIndex + 1}",
                ParentClusterKey = source.ClusterKey,
                LineageOriginAnalysisId = source.SemanticAnalysisResultId,
                CentroidPriceP50 = summary?.MedianPrice is double mp ? (decimal)mp : null,
                MarketCategory = source.MarketCategory,
                CreatedAt = DateTime.UtcNow,
            };
            _context.SemanticClusters.Add(newCluster);
            newClusters.Add(newCluster);
        }
        await _context.SaveChangesAsync(ct);

        // Reassign members to their new sub-clusters.
        var reassigned = 0;
        foreach (var item in members)
        {
            if (!assignment.TryGetValue(item.Id, out var info)) continue;
            if (info.SubIndex < 0 || info.SubIndex >= newClusters.Count) continue;
            item.SemanticClusterId = newClusters[info.SubIndex].Id;
            item.SimilarityScore = info.Similarity;
            reassigned++;
        }
        // CRITICAL: flush in-memory reassignments BEFORE the catch-all bulk
        // update. ExecuteUpdateAsync hits the DB directly and would otherwise
        // see the source.Id rows that EF Change Tracker has already remapped,
        // double-moving them to newClusters[0]. (Audit finding BLOCKER.)
        await _context.SaveChangesAsync(ct);

        // Items that Python didn't return an assignment for (rare — only if
        // the embed call dropped one) stay on the source which we're about
        // to delete. Move them to the first sub-cluster as a fallback so
        // nothing is orphaned.
        if (newClusters.Count > 0)
        {
            await _context.SemanticClusterItems
                .Where(i => i.SemanticClusterId == source.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.SemanticClusterId, newClusters[0].Id), ct);
        }

        // Recount sizes per-cluster from the actual member counts. Using
        // per-cluster CountAsync so clusters that ended up empty get 0
        // (a GroupBy would silently omit them and leave Size stale).
        foreach (var c in newClusters)
        {
            c.Size = await _context.SemanticClusterItems
                .Where(i => i.SemanticClusterId == c.Id)
                .CountAsync(ct);
        }

        _context.SemanticClusters.Remove(source);

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "split",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = clusterKey,
            ClusterKeyAfter = string.Join(",", newClusters.Select(c => c.ClusterKey)),
            ItemsAffected = reassigned,
            PayloadJson = JsonSerializer.Serialize(new
            {
                algorithm = request.Algorithm,
                k = request.K,
                randomSeed = request.RandomSeed,
                newKeys = newClusters.Select(c => c.ClusterKey),
                centroidSummaries = splitResult.CentroidSummaries,
            }),
        });

        await _context.SaveChangesAsync(ct);

        if (_broadcaster is not null)
        {
            try
            {
                foreach (var c in newClusters)
                {
                    await _broadcaster.BroadcastClusterChangedAsync(c.ClusterKey, "split", actorUserId, ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "split broadcast failed");
            }
        }

        _logger.LogInformation(
            "Cluster split: {Source} → {K} sub-clusters by {User} ({Items} items)",
            clusterKey, splitResult.K, actorUserId, reassigned);

        return new SplitResult(
            SourceKey: clusterKey,
            NewClusterKeys: newClusters.Select(c => c.ClusterKey).ToList(),
            TotalItemsMoved: reassigned);
    }

    public async Task<ResyncResult?> RecomputeCentroidAsync(
        string clusterKey,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        if (_pythonOps is null)
        {
            throw new InvalidOperationException(
                "Centroid recompute requires the Python cluster ops client; service is not registered.");
        }
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var cluster = await _context.SemanticClusters
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        var members = await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == cluster.Id && !i.IsOutlier)
            .ToListAsync(ct);
        if (members.Count == 0)
        {
            return new ResyncResult(clusterKey, false, 0, 0, 0);
        }

        var payload = members
            .Select(i => new Python.ClusterMemberPayload(
                ItemId: i.Id.ToString(),
                // Title fallback chain mirrors Split / SuggestLabel so the
                // embedding text the Python service builds is identical
                // across mutations.
                Title: !string.IsNullOrWhiteSpace(i.ItemTitle)
                    ? i.ItemTitle
                    : i.BoatListing != null
                        ? $"{i.BoatListing.Year} {i.BoatListing.Make} {i.BoatListing.Model}".Trim()
                        : null,
                Make: i.BoatListing?.Make,
                Model: i.BoatListing?.Model,
                Year: i.BoatListing?.Year,
                Price: i.BoatListing?.Price,
                Length: i.BoatListing?.LengthOverall,
                Description: i.BoatListing?.Description))
            .ToList();

        var pythonResult = await _pythonOps.ResyncCentroidAsync(
            clusterKey: clusterKey,
            members: payload,
            collection: "content_clusters",
            ct: ct);
        if (pythonResult is null)
        {
            throw new InvalidOperationException(
                "Python resync call returned no result (service unavailable or error response).");
        }

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "resync",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = clusterKey,
            ClusterKeyAfter = clusterKey,
            ItemsAffected = pythonResult.MembersIndexed,
            PayloadJson = JsonSerializer.Serialize(new
            {
                centroidUpserted = pythonResult.CentroidUpserted,
                membersIndexed = pythonResult.MembersIndexed,
                membersFailed = pythonResult.MembersFailed,
                centroidDimension = pythonResult.CentroidDimension,
            }),
        });
        await _context.SaveChangesAsync(ct);

        if (_broadcaster is not null)
        {
            try
            {
                await _broadcaster.BroadcastClusterChangedAsync(clusterKey, "resync", actorUserId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "resync broadcast failed for {ClusterKey}", clusterKey);
            }
        }

        _logger.LogInformation(
            "Cluster centroid resync: {ClusterKey} by {User} (centroid={Centroid} members={Indexed}/{Failed})",
            clusterKey, actorUserId, pythonResult.CentroidUpserted,
            pythonResult.MembersIndexed, pythonResult.MembersFailed);

        return new ResyncResult(
            ClusterKey: clusterKey,
            CentroidUpserted: pythonResult.CentroidUpserted,
            MembersIndexed: pythonResult.MembersIndexed,
            MembersFailed: pythonResult.MembersFailed,
            CentroidDimension: pythonResult.CentroidDimension);
    }

    public async Task<bool> MarkItemOutlierAsync(
        string clusterKey,
        int itemId,
        bool isOutlier,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default)
    {
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return false;

        var item = await _context.SemanticClusterItems
            .Include(i => i.SemanticCluster)
            .FirstOrDefaultAsync(i => i.Id == itemId
                && i.SemanticCluster != null
                && i.SemanticCluster.SemanticAnalysisResultId == analysisId
                && i.SemanticCluster.ClusterKey == clusterKey, ct);
        if (item is null) return false;
        if (item.IsOutlier == isOutlier)
        {
            return true; // Idempotent.
        }

        item.IsOutlier = isOutlier;

        _context.ClusterOperationAudits.Add(new ClusterOperationAudit
        {
            Operation = "mark_outlier",
            ActorUserId = actorUserId,
            AnalysisResultId = analysisId.Value,
            ClusterKeyBefore = clusterKey,
            ClusterKeyAfter = clusterKey,
            ItemsAffected = 1,
            PayloadJson = JsonSerializer.Serialize(new
            {
                clusterKey,
                itemId,
                isOutlier,
                title = item.ItemTitle,
            }),
        });

        await _context.SaveChangesAsync(ct);

        if (_broadcaster is not null)
        {
            try
            {
                await _broadcaster.BroadcastClusterChangedAsync(clusterKey, "mark_outlier", actorUserId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "mark_outlier broadcast failed for {ClusterKey}", clusterKey);
            }
        }

        return true;
    }
}
