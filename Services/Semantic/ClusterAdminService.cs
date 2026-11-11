using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Clusters;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic.Sub;

public sealed class ClusterAdminService : IClusterAdminService
{
    private readonly SailboatNexusContext _context;
    private readonly SailNexus.Services.Python.IPythonClusterOpsClient? _pythonOps;
    private readonly IBoatIndexingService? _indexing;
    private readonly IClusterMaintenanceService? _maintenance;
    private readonly ILogger<ClusterAdminService> _logger;

    public ClusterAdminService(
        SailboatNexusContext context,
        ILogger<ClusterAdminService> logger,
        SailNexus.Services.Python.IPythonClusterOpsClient? pythonOps = null,
        IBoatIndexingService? indexing = null,
        IClusterMaintenanceService? maintenance = null)
    {
        _context = context;
        _pythonOps = pythonOps;
        _indexing = indexing;
        _maintenance = maintenance;
        _logger = logger;
    }

    public async Task<ClusterOverviewDto> GetOverviewAsync(CancellationToken ct = default)
    {
        var active = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.IsActiveAnalysis && r.AnalysisType == SemanticAnalysisType.Clustering)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);

        int clusterCount = 0, itemCount = 0, outlierClusterCount = 0;
        decimal? avgSilhouette = null, avgCoherence = null;
        string? algorithm = null;

        if (active != null)
        {
            var clusters = await _context.SemanticClusters
                .AsNoTracking()
                .Where(c => c.SemanticAnalysisResultId == active.Id)
                .Select(c => new { c.Id, c.IsOutlier, c.SilhouetteScore, c.CoherenceScore, c.AlgorithmUsed })
                .ToListAsync(ct);

            clusterCount = clusters.Count;
            outlierClusterCount = clusters.Count(c => c.IsOutlier);
            algorithm = clusters.Select(c => c.AlgorithmUsed).FirstOrDefault(a => !string.IsNullOrEmpty(a));

            var nonOutliers = clusters.Where(c => !c.IsOutlier).ToList();
            avgSilhouette = nonOutliers.Where(c => c.SilhouetteScore.HasValue).Any()
                ? nonOutliers.Where(c => c.SilhouetteScore.HasValue).Average(c => c.SilhouetteScore!.Value)
                : null;
            avgCoherence = nonOutliers.Any()
                ? nonOutliers.Average(c => c.CoherenceScore)
                : null;

            itemCount = await _context.SemanticClusterItems
                .AsNoTracking()
                .Where(i => i.SemanticCluster != null
                    && i.SemanticCluster.SemanticAnalysisResultId == active.Id)
                .CountAsync(ct);
        }

        var (coverage, qdrantPointCount, indexed, stale, neverIndexed) = await ComputeEmbeddingCoverageAsync(ct);
        var sqlItemCount = await _context.SemanticClusterItems.AsNoTracking().CountAsync(ct);
        var drift = qdrantPointCount.HasValue ? Math.Abs(qdrantPointCount.Value - sqlItemCount) : 0;

        var recent = await ListAnalysesInternalAsync(1, 5, ct);

        return new ClusterOverviewDto(
            ActiveAnalysisId: active?.Id,
            ActiveAnalysisAlgorithm: algorithm,
            ActiveAnalysisCreatedAt: active?.CreatedAt,
            ClusterCount: clusterCount,
            ItemCount: itemCount,
            OutlierClusterCount: outlierClusterCount,
            AverageSilhouette: avgSilhouette,
            AverageCoherence: avgCoherence,
            EmbeddingCoveragePercent: coverage,
            QdrantSqlDriftCount: drift,
            RecentAnalyses: recent);
    }

    public async Task<PagedClusterResult<ClusterSummaryDto>> ListClustersAsync(
        ClusterListQuery query, CancellationToken ct = default)
    {
        var analysisId = query.AnalysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null)
        {
            return new PagedClusterResult<ClusterSummaryDto>(Array.Empty<ClusterSummaryDto>(), query.Page, query.PageSize, 0);
        }

        var baseQuery = _context.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == analysisId);

        if (!string.IsNullOrWhiteSpace(query.Filter))
        {
            var f = query.Filter.Trim().ToLower();
            baseQuery = baseQuery.Where(c =>
                EF.Functions.Like(c.Label.ToLower(), $"%{f}%")
                || EF.Functions.Like(c.ClusterKey.ToLower(), $"%{f}%")
                || (c.MarketCategory != null && EF.Functions.Like(c.MarketCategory.ToLower(), $"%{f}%"))
                || (c.KeyThemes != null && EF.Functions.Like(c.KeyThemes.ToLower(), $"%{f}%")));
        }

        baseQuery = query.Sort?.ToLowerInvariant() switch
        {
            "coherence" => baseQuery.OrderByDescending(c => c.CoherenceScore),
            "silhouette" => baseQuery.OrderByDescending(c => c.SilhouetteScore),
            "pricep50" => baseQuery.OrderByDescending(c => c.CentroidPriceP50),
            "label" => baseQuery.OrderBy(c => c.Label),
            _ => baseQuery.OrderByDescending(c => c.Size),
        };

        var totalCount = await baseQuery.CountAsync(ct);
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var rows = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ClusterSummaryDto(
                c.ClusterKey,
                c.Label,
                c.Size,
                c.CoherenceScore,
                c.SilhouetteScore,
                c.AlgorithmUsed,
                c.CentroidPriceP50,
                c.MarketCategory,
                c.ParentClusterKey,
                c.IsOutlier,
                c.SemanticAnalysisResultId))
            .ToListAsync(ct);

        return new PagedClusterResult<ClusterSummaryDto>(rows, page, pageSize, totalCount);
    }

    public async Task<ClusterDetailDto?> GetClusterByKeyAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default)
    {
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var cluster = await _context.SemanticClusters
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        var representatives = await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == cluster.Id)
            .OrderByDescending(i => i.IsRepresentative)
            .ThenByDescending(i => i.SimilarityScore)
            .Take(10)
            .ToListAsync(ct);

        var lastOp = await _context.ClusterOperationAudits
            .AsNoTracking()
            .Where(a => a.ClusterKeyAfter == clusterKey || a.ClusterKeyBefore == clusterKey)
            .OrderByDescending(a => a.OccurredAt)
            .Select(a => new { a.OccurredAt, a.Operation })
            .FirstOrDefaultAsync(ct);

        var summary = new ClusterSummaryDto(
            cluster.ClusterKey, cluster.Label, cluster.Size, cluster.CoherenceScore,
            cluster.SilhouetteScore, cluster.AlgorithmUsed, cluster.CentroidPriceP50,
            cluster.MarketCategory, cluster.ParentClusterKey, cluster.IsOutlier,
            cluster.SemanticAnalysisResultId);

        return new ClusterDetailDto(
            Summary: summary,
            Description: cluster.Description,
            KeyThemes: cluster.KeyThemes,
            CentroidPriceP10: cluster.CentroidPriceP10,
            CentroidPriceP90: cluster.CentroidPriceP90,
            LineageOriginAnalysisId: cluster.LineageOriginAnalysisId,
            CreatedAt: cluster.CreatedAt,
            RepresentativeItems: representatives.Select(MapMember).ToList(),
            LastOperationAt: lastOp?.OccurredAt,
            LastOperationKind: lastOp?.Operation);
    }

    public async Task<PagedClusterResult<ClusterMemberDto>> GetMembersAsync(
        string clusterKey, MemberListQuery query, int? analysisResultId = null,
        CancellationToken ct = default)
    {
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null)
        {
            return new PagedClusterResult<ClusterMemberDto>(Array.Empty<ClusterMemberDto>(), query.Page, query.PageSize, 0);
        }

        var clusterId = await _context.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);
        if (clusterId is null)
        {
            return new PagedClusterResult<ClusterMemberDto>(Array.Empty<ClusterMemberDto>(), query.Page, query.PageSize, 0);
        }

        var baseQuery = _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == clusterId);

        baseQuery = query.Sort?.ToLowerInvariant() switch
        {
            "priceresidual" => baseQuery.OrderByDescending(i => i.PriceResidual),
            "distance" => baseQuery.OrderBy(i => i.DistanceFromCentroid),
            _ => baseQuery.OrderByDescending(i => i.SimilarityScore),
        };

        var totalCount = await baseQuery.CountAsync(ct);
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var rows = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedClusterResult<ClusterMemberDto>(
            rows.Select(MapMember).ToList(), page, pageSize, totalCount);
    }

    public async Task<ClusterQualityDto?> GetQualityAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default)
    {
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var cluster = await _context.SemanticClusters
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        var items = await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == cluster.Id && !i.IsOutlier)
            .ToListAsync(ct);

        // Try Python for real per-item silhouette. Falls back to the
        // similarity-derived approximation if Python is unavailable so the
        // page always renders.
        SailNexus.Services.Python.ClusterQualityFromPythonDto? pythonQuality = null;
        if (_pythonOps is not null && items.Count >= 2)
        {
            var others = await LoadComparisonClusterMembersAsync(cluster, ct);
            var memberPayload = items.Select(MapToPayload).ToList();
            var otherPayload = others.Select(MapToPayload).ToList();
            pythonQuality = await _pythonOps.ComputeQualityAsync(
                clusterKey: cluster.ClusterKey,
                members: memberPayload,
                otherMembers: otherPayload.Count > 0 ? otherPayload : null,
                ct: ct);
        }

        IEnumerable<double> silhouetteValues;
        if (pythonQuality != null && pythonQuality.Items.Count > 0 && pythonQuality.MeanSilhouette.HasValue)
        {
            silhouetteValues = pythonQuality.Items.Select(i => i.Silhouette);
        }
        else
        {
            silhouetteValues = items.Select(i => (double)(i.SimilarityScore * 2m - 1m));
        }

        var silhouetteBuckets = BuildHistogram(silhouetteValues, -1, 1, 10);
        var residualBuckets = BuildHistogram(
            items.Where(i => i.PriceResidual.HasValue).Select(i => (double)i.PriceResidual!.Value),
            -50_000, 50_000, 10);
        var distanceBuckets = BuildHistogram(
            pythonQuality?.Items.Select(i => i.DistanceFromCentroid)
                ?? items.Where(i => i.DistanceFromCentroid.HasValue)
                    .Select(i => (double)i.DistanceFromCentroid!.Value),
            0, pythonQuality is null ? 1 : 4, 10);

        return new ClusterQualityDto(
            ClusterKey: cluster.ClusterKey,
            AnalysisResultId: cluster.SemanticAnalysisResultId,
            Silhouette: pythonQuality?.MeanSilhouette.HasValue == true
                ? (decimal)pythonQuality.MeanSilhouette.Value
                : cluster.SilhouetteScore,
            Coherence: cluster.CoherenceScore,
            SilhouetteHistogram: silhouetteBuckets,
            PriceResidualHistogram: residualBuckets,
            DistanceDistribution: distanceBuckets);
    }

    private async Task<List<SemanticClusterItem>> LoadComparisonClusterMembersAsync(
        SemanticCluster cluster, CancellationToken ct)
    {
        // Pick the nearest other cluster by centroid-price proximity (cheap
        // proxy when the SQL side doesn't have embeddings). Pull up to 200
        // members so the silhouette estimate is meaningful without exploding
        // the embedding budget.
        var siblingId = await _context.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == cluster.SemanticAnalysisResultId
                && c.Id != cluster.Id
                && c.CentroidPriceP50 != null)
            .OrderBy(c => Math.Abs((c.CentroidPriceP50 ?? 0) - (cluster.CentroidPriceP50 ?? 0)))
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);
        if (siblingId is null) return new List<SemanticClusterItem>();

        return await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == siblingId && !i.IsOutlier)
            .OrderByDescending(i => i.SimilarityScore)
            .Take(200)
            .ToListAsync(ct);
    }

    private static SailNexus.Services.Python.ClusterMemberPayload MapToPayload(SemanticClusterItem i)
        => new(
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
            Description: i.BoatListing?.Description);

    public async Task<ClusterLineageDto?> GetLineageAsync(
        string clusterKey, CancellationToken ct = default)
    {
        var clusterRows = await _context.SemanticClusters
            .AsNoTracking()
            .Include(c => c.SemanticAnalysisResult)
            .Where(c => c.ClusterKey == clusterKey)
            .OrderBy(c => c.SemanticAnalysisResultId)
            .Select(c => new
            {
                c.Id,
                c.SemanticAnalysisResultId,
                CreatedAt = c.SemanticAnalysisResult!.CreatedAt,
                c.Size,
                c.CoherenceScore,
                c.SilhouetteScore,
                c.ParentClusterKey,
            })
            .ToListAsync(ct);
        if (clusterRows.Count == 0) return null;

        // Pull the boat-listing membership for each analysis appearance so
        // we can compute the Jaccard overlap between consecutive points
        // (|A∩B| / |A∪B| on the BoatListingId set). Boats with no
        // BoatListingId are skipped because the set-intersection would be
        // ambiguous; they're a tiny minority in practice.
        var clusterIds = clusterRows.Select(r => r.Id).ToList();
        var membership = await _context.SemanticClusterItems
            .AsNoTracking()
            .Where(i => clusterIds.Contains(i.SemanticClusterId)
                && i.BoatListingId != null
                && !i.IsOutlier)
            .Select(i => new { i.SemanticClusterId, BoatListingId = i.BoatListingId!.Value })
            .ToListAsync(ct);
        var bySnapshot = membership
            .GroupBy(m => m.SemanticClusterId)
            .ToDictionary(g => g.Key, g => new HashSet<int>(g.Select(m => m.BoatListingId)));

        var points = new List<ClusterLineagePointDto>(clusterRows.Count);
        HashSet<int>? previousSet = null;
        foreach (var r in clusterRows)
        {
            bySnapshot.TryGetValue(r.Id, out var currentSet);
            currentSet ??= new HashSet<int>();
            double? jaccard = null;
            if (previousSet is not null && (previousSet.Count > 0 || currentSet.Count > 0))
            {
                var intersection = previousSet.Intersect(currentSet).Count();
                var union = previousSet.Count + currentSet.Count - intersection;
                jaccard = union == 0 ? 1.0 : (double)intersection / union;
                jaccard = Math.Round(jaccard.Value, 4);
            }

            points.Add(new ClusterLineagePointDto(
                r.SemanticAnalysisResultId,
                r.CreatedAt,
                r.Size,
                r.CoherenceScore,
                r.SilhouetteScore,
                r.ParentClusterKey,
                JaccardWithPrevious: jaccard));

            previousSet = currentSet;
        }

        return new ClusterLineageDto(clusterKey, points);
    }

    public async Task<ClusterInsightsDto?> GetInsightsAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default)
    {
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var cluster = await _context.SemanticClusters
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        // Top deals = highest PriceResidual in this cluster.
        var topDeals = await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == cluster.Id
                && !i.IsOutlier
                && i.PriceResidual.HasValue)
            .OrderByDescending(i => i.PriceResidual)
            .Take(10)
            .ToListAsync(ct);

        // Dominant features parsed from cluster.CentroidFeaturesJson when present.
        var features = ParseDominantFeatures(cluster.CentroidFeaturesJson);

        var momentum = await ComputePriceMomentumAsync(cluster.Id, ct);

        return new ClusterInsightsDto(
            ClusterKey: cluster.ClusterKey,
            PriceMomentum30dPercent: momentum.Days30,
            PriceMomentum60dPercent: momentum.Days60,
            PriceMomentum90dPercent: momentum.Days90,
            DominantFeatures: features,
            TopDeals: topDeals.Select(MapMember).ToList());
    }

    public async Task<ClusterHealthDto> GetHealthAsync(CancellationToken ct = default)
    {
        var (coverage, qdrant, indexed, stale, neverIndexed) = await ComputeEmbeddingCoverageAsync(ct);
        var sqlItemCount = await _context.SemanticClusterItems.AsNoTracking().CountAsync(ct);
        var drift = qdrant.HasValue ? Math.Abs(qdrant.Value - sqlItemCount) : 0;
        var lastReconcileAt = _maintenance is null
            ? null
            : await _maintenance.GetLastReconcileAtAsync(ct);

        return new ClusterHealthDto(
            EmbeddingCoveragePercent: coverage,
            IndexedCount: indexed,
            StaleCount: stale,
            NeverIndexedCount: neverIndexed,
            QdrantPointCount: qdrant,
            SqlClusterItemCount: sqlItemCount,
            DriftCount: drift,
            LastReconcileAt: lastReconcileAt);
    }

    public async Task<PagedClusterResult<AnalysisSummaryDto>> ListAnalysesAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var totalCount = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.AnalysisType == SemanticAnalysisType.Clustering)
            .CountAsync(ct);

        var rows = await ListAnalysesInternalAsync(page, pageSize, ct);
        return new PagedClusterResult<AnalysisSummaryDto>(rows, page, pageSize, totalCount);
    }

    public async Task<SailNexus.Services.Python.ClusterLabelSuggestionsDto?> SuggestLabelAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default)
    {
        if (_pythonOps is null)
        {
            _logger.LogWarning("SuggestLabelAsync called but PythonClusterOpsClient is not registered");
            return null;
        }
        var analysisId = analysisResultId ?? await GetActiveAnalysisIdAsync(ct);
        if (analysisId is null) return null;

        var cluster = await _context.SemanticClusters
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.SemanticAnalysisResultId == analysisId && c.ClusterKey == clusterKey, ct);
        if (cluster is null) return null;

        var representatives = await _context.SemanticClusterItems
            .AsNoTracking()
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticClusterId == cluster.Id && !i.IsOutlier)
            .OrderByDescending(i => i.IsRepresentative)
            .ThenByDescending(i => i.SimilarityScore)
            .Take(12)
            .ToListAsync(ct);

        var payload = representatives
            .Select(i => new SailNexus.Services.Python.ClusterMemberPayload(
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
        if (payload.Count == 0) return null;

        return await _pythonOps.SuggestLabelAsync(
            clusterKey: clusterKey,
            algorithm: cluster.AlgorithmUsed,
            marketCategory: cluster.MarketCategory,
            currentLabel: cluster.Label,
            representativeItems: payload,
            ct: ct);
    }

    // ─── Helpers ──────────────────────────────────────────────────────

    private async Task<List<AnalysisSummaryDto>> ListAnalysesInternalAsync(int page, int pageSize, CancellationToken ct)
    {
        var skip = (page - 1) * pageSize;

        var rows = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.AnalysisType == SemanticAnalysisType.Clustering)
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.AnalysisId,
                r.IsActiveAnalysis,
                r.CreatedAt,
                ClusterCount = r.SemanticClusters.Count(),
                ItemCount = r.SemanticClusters.SelectMany(c => c.Items).Count(),
                AverageSilhouette = r.SemanticClusters
                    .Where(c => !c.IsOutlier && c.SilhouetteScore != null)
                    .Average(c => (decimal?)c.SilhouetteScore),
                AverageCoherence = r.SemanticClusters
                    .Where(c => !c.IsOutlier)
                    .Average(c => (decimal?)c.CoherenceScore),
                Algorithm = r.SemanticClusters
                    .Where(c => c.AlgorithmUsed != "")
                    .Select(c => c.AlgorithmUsed)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows.Select(r => new AnalysisSummaryDto(
            r.Id, r.AnalysisId ?? string.Empty, r.Algorithm, r.CreatedAt, r.IsActiveAnalysis,
            r.ClusterCount, r.ItemCount, r.AverageSilhouette, r.AverageCoherence,
            TriggeredByUserId: null)).ToList();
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

    private async Task<(decimal Coverage, int? Qdrant, int Indexed, int Stale, int NeverIndexed)>
        ComputeEmbeddingCoverageAsync(CancellationToken ct)
    {
        var staleThreshold = DateTime.UtcNow.AddDays(-1);
        var total = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted)
            .CountAsync(ct);
        if (total == 0) return (100m, null, 0, 0, 0);

        var indexed = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted && b.LastIndexedAt != null)
            .CountAsync(ct);

        var stale = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted
                && b.LastIndexedAt != null
                && b.LastIndexedAt < staleThreshold)
            .CountAsync(ct);

        var neverIndexed = total - indexed;
        var coverage = total == 0 ? 0m : Math.Round(100m * indexed / total, 2);

        // Real Qdrant point count via the existing IBoatIndexingService /
        // Python /api/v1/semantic/index-stats call. Returns null when the
        // service is unreachable so the UI can render "Qdrant unreachable"
        // instead of a misleading zero.
        int? qdrant = null;
        if (_indexing is not null)
        {
            try
            {
                var health = await _indexing.GetHealthAsync(ct);
                qdrant = health.VectorServiceAvailable ? health.VectorPointCount : null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "ClusterAdminService: GetHealthAsync (Python /index-stats) failed; surfacing null Qdrant count");
            }
        }
        return (coverage, qdrant, indexed, stale, neverIndexed);
    }

    private static (decimal? Days30, decimal? Days60, decimal? Days90) Empty()
        => (null, null, null);

    private async Task<(decimal? Days30, decimal? Days60, decimal? Days90)>
        ComputePriceMomentumAsync(int clusterId, CancellationToken ct)
    {
        var boatIds = await _context.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.SemanticClusterId == clusterId && i.BoatListingId != null && !i.IsOutlier)
            .Select(i => i.BoatListingId!.Value)
            .ToListAsync(ct);
        if (boatIds.Count == 0) return Empty();

        var now = DateTime.UtcNow;
        async Task<decimal?> WindowAvgAsync(DateTime from)
        {
            var avg = await _context.PriceHistories
                .AsNoTracking()
                .Where(p => boatIds.Contains(p.BoatListingId)
                    && p.RecordedDate >= from)
                .Select(p => (decimal?)p.Price)
                .AverageAsync(ct);
            return avg;
        }

        var current = await _context.BoatListings
            .AsNoTracking()
            .Where(b => boatIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
            .Select(b => (decimal?)b.Price)
            .AverageAsync(ct);
        if (!current.HasValue) return Empty();

        async Task<decimal?> MomentumAsync(int days)
        {
            var historical = await WindowAvgAsync(now.AddDays(-days));
            if (!historical.HasValue || historical.Value == 0m) return null;
            return Math.Round(100m * (current.Value - historical.Value) / historical.Value, 2);
        }

        return (await MomentumAsync(30), await MomentumAsync(60), await MomentumAsync(90));
    }

    private static IReadOnlyList<DominantFeatureDto> ParseDominantFeatures(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<DominantFeatureDto>();
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                return Array.Empty<DominantFeatureDto>();

            var features = new List<DominantFeatureDto>();
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == System.Text.Json.JsonValueKind.Number
                    && prop.Value.TryGetDouble(out var weight))
                {
                    features.Add(new DominantFeatureDto(prop.Name, weight));
                }
            }
            return features
                .OrderByDescending(f => Math.Abs(f.Weight))
                .Take(8)
                .ToList();
        }
        catch
        {
            return Array.Empty<DominantFeatureDto>();
        }
    }

    private static ClusterMemberDto MapMember(SemanticClusterItem i) => new(
        Id: i.Id,
        BoatListingId: i.BoatListingId,
        Title: !string.IsNullOrWhiteSpace(i.ItemTitle)
            ? i.ItemTitle
            : (i.BoatListing != null
                ? $"{i.BoatListing.Year} {i.BoatListing.Make} {i.BoatListing.Model}".Trim()
                : "Unknown"),
        Url: i.ItemUrl ?? i.BoatListing?.SourceUrl,
        Price: i.BoatListing?.Price,
        Year: i.BoatListing?.Year,
        Length: i.BoatListing?.LengthOverall,
        Make: i.BoatListing?.Make,
        Model: i.BoatListing?.Model,
        SimilarityScore: i.SimilarityScore,
        DistanceFromCentroid: i.DistanceFromCentroid,
        PriceResidual: i.PriceResidual,
        IsRepresentative: i.IsRepresentative,
        IsOutlier: i.IsOutlier);

    private static List<HistogramBucketDto> BuildHistogram(
        IEnumerable<double> values, double min, double max, int bucketCount)
    {
        var buckets = new int[bucketCount];
        var width = (max - min) / bucketCount;
        if (width <= 0) return Enumerable.Range(0, bucketCount)
            .Select(_ => new HistogramBucketDto(min, max, 0))
            .ToList();

        foreach (var v in values)
        {
            var clamped = Math.Clamp(v, min, max - 1e-9);
            var index = (int)((clamped - min) / width);
            if (index < 0) index = 0;
            if (index >= bucketCount) index = bucketCount - 1;
            buckets[index]++;
        }

        var output = new List<HistogramBucketDto>(bucketCount);
        for (var i = 0; i < bucketCount; i++)
        {
            output.Add(new HistogramBucketDto(
                Math.Round(min + i * width, 4),
                Math.Round(min + (i + 1) * width, 4),
                buckets[i]));
        }
        return output;
    }
}
