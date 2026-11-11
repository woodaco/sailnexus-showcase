using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.MarketMap;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Idempotency;

namespace SailNexus.Managers.Concrete.MarketMap;

/// <summary>
/// Read + write implementation for the Market Map feature. All read paths
/// scope to the single <see cref="SemanticAnalysisResult.IsActiveAnalysis"/>=true
/// row of <see cref="SemanticAnalysisType.Clustering"/>, so callers never see
/// a mix of stale and fresh clusters.
/// </summary>
public sealed class MarketMapManager : IMarketMapManager
{
    private const int MaxSamplePointsPerSummary = 50;
    private const int OutlierTopN = 10;
    private const int RepresentativeTopN = 5;

    private static readonly TimeSpan ReclusterIdempotencyTtl = TimeSpan.FromSeconds(30);

    private readonly SailboatNexusContext _db;
    private readonly IBackgroundJobClient _backgroundJobs;
    private readonly IIdempotencyService _idempotency;
    private readonly Services.Semantic.ISemanticBroadcaster _broadcaster;
    private readonly ILogger<MarketMapManager> _logger;

    public MarketMapManager(
        SailboatNexusContext db,
        IBackgroundJobClient backgroundJobs,
        IIdempotencyService idempotency,
        Services.Semantic.ISemanticBroadcaster broadcaster,
        ILogger<MarketMapManager> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _backgroundJobs = backgroundJobs ?? throw new ArgumentNullException(nameof(backgroundJobs));
        _idempotency = idempotency ?? throw new ArgumentNullException(nameof(idempotency));
        _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PagedResult<MarketSegmentSummaryDto>> GetSegmentsAsync(
        SegmentSearchQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var activeId = await GetActiveAnalysisIdAsync(cancellationToken);
        if (activeId is null)
        {
            return PagedResult<MarketSegmentSummaryDto>.Create(new List<MarketSegmentSummaryDto>(), 0, query.Page, query.PageSize);
        }

        var clusters = _db.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == activeId);

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            clusters = clusters.Where(c =>
                EF.Functions.Like(c.Label, $"%{term}%") ||
                (c.KeyThemes != null && EF.Functions.Like(c.KeyThemes, $"%{term}%")));
        }

        if (!string.IsNullOrWhiteSpace(query.MarketCategory))
        {
            clusters = clusters.Where(c => c.MarketCategory == query.MarketCategory);
        }

        if (query.MinCoherence is { } minCoh)
        {
            clusters = clusters.Where(c => c.CoherenceScore >= minCoh);
        }

        if (query.MinSize is { } minSize)
        {
            clusters = clusters.Where(c => c.Size >= minSize);
        }

        if (query.MinCentroidPrice is { } minPrice)
        {
            clusters = clusters.Where(c => c.CentroidPriceP50 >= minPrice);
        }

        if (query.MaxCentroidPrice is { } maxPrice)
        {
            clusters = clusters.Where(c => c.CentroidPriceP50 <= maxPrice);
        }

        // W7-8: outlier-rich + representative filters. Both push to SQL via
        // navigation-collection aggregates so we don't paginate after pulling
        // every cluster's items into memory.
        if (query.OutlierCountMin is { } minOutliers && minOutliers > 0)
        {
            clusters = clusters.Where(c =>
                c.Items.Count(i => i.PriceResidual != null && i.PriceResidual > 0) >= minOutliers);
        }

        if (query.IsRepresentativeOnly)
        {
            clusters = clusters.Where(c => c.Items.Any(i => i.IsRepresentative));
        }

        var total = await clusters.CountAsync(cancellationToken);

        var page = await clusters
            .OrderByDescending(c => c.CoherenceScore)
            .ThenByDescending(c => c.Size)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(c => new
            {
                Cluster = c,
                SamplePoints = c.Items
                    .Where(i => i.BoatListingId != null && i.BoatListing != null)
                    .OrderByDescending(i => i.SimilarityScore)
                    .Take(MaxSamplePointsPerSummary)
                    .Select(i => new MarketSegmentSamplePointDto(
                        i.BoatListingId!.Value,
                        i.BoatListing!.Price,
                        i.BoatListing.LengthOverall,
                        i.BoatListing.Year,
                        i.BoatListing.Make,
                        i.BoatListing.Model,
                        i.BoatListing.MainImageUrl,
                        i.SimilarityScore))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var items = page
            .Select(row => new MarketSegmentSummaryDto(
                row.Cluster.ClusterId,
                row.Cluster.Label,
                row.Cluster.Description,
                row.Cluster.Size,
                row.Cluster.CoherenceScore,
                row.Cluster.SilhouetteScore,
                row.Cluster.AlgorithmUsed,
                row.Cluster.CentroidPriceP10,
                row.Cluster.CentroidPriceP50,
                row.Cluster.CentroidPriceP90,
                null, // AverageLength is in centroid features JSON; left null in summary
                row.Cluster.MarketCategory,
                ParseKeyThemes(row.Cluster.KeyThemes),
                row.SamplePoints,
                row.Cluster.CreatedAt))
            .ToList();

        return PagedResult<MarketSegmentSummaryDto>.Create(items, total, query.Page, query.PageSize);
    }

    public async Task<SegmentDetailDto?> GetSegmentDetailAsync(
        string segmentId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(segmentId);

        var activeId = await GetActiveAnalysisIdAsync(cancellationToken);
        if (activeId is null) return null;

        var cluster = await _db.SemanticClusters
            .AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.SemanticAnalysisResultId == activeId && c.ClusterId == segmentId,
                cancellationToken);
        if (cluster is null) return null;

        var boats = await LoadSegmentBoatsAsync(cluster.Id, cancellationToken);

        var representatives = boats
            .Where(b => b.IsRepresentative)
            .Take(RepresentativeTopN)
            .ToList();

        // Outliers = largest positive PriceResidual (underpriced relative to centroid).
        var outliers = boats
            .Where(b => b.PriceResidual is > 0)
            .OrderByDescending(b => b.PriceResidual)
            .Take(OutlierTopN)
            .ToList();

        var summary = new MarketSegmentSummaryDto(
            cluster.ClusterId,
            cluster.Label,
            cluster.Description,
            cluster.Size,
            cluster.CoherenceScore,
            cluster.SilhouetteScore,
            cluster.AlgorithmUsed,
            cluster.CentroidPriceP10,
            cluster.CentroidPriceP50,
            cluster.CentroidPriceP90,
            null,
            cluster.MarketCategory,
            ParseKeyThemes(cluster.KeyThemes),
            boats.Take(MaxSamplePointsPerSummary)
                .Select(b => new MarketSegmentSamplePointDto(
                    b.BoatListingId,
                    b.Price,
                    b.LengthFt,
                    b.Year,
                    b.Make,
                    b.Model,
                    b.ImageUrl,
                    b.SimilarityScore))
                .ToList(),
            cluster.CreatedAt);

        var distributions = BuildDistributions(boats);

        return new SegmentDetailDto(summary, distributions, representatives, outliers, boats.Count);
    }

    public async Task<PagedResult<SegmentBoatDto>> GetSegmentBoatsAsync(
        string segmentId,
        int page,
        int pageSize,
        bool outliersFirst,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(segmentId);
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;

        var activeId = await GetActiveAnalysisIdAsync(cancellationToken);
        if (activeId is null)
        {
            return PagedResult<SegmentBoatDto>.Create(new List<SegmentBoatDto>(), 0, page, pageSize);
        }

        var clusterPk = await _db.SemanticClusters
            .AsNoTracking()
            .Where(c => c.SemanticAnalysisResultId == activeId && c.ClusterId == segmentId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (clusterPk is null)
        {
            return PagedResult<SegmentBoatDto>.Create(new List<SegmentBoatDto>(), 0, page, pageSize);
        }

        var baseQuery = _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.SemanticClusterId == clusterPk.Value && i.BoatListingId != null && i.BoatListing != null);

        var total = await baseQuery.CountAsync(cancellationToken);

        var ordered = outliersFirst
            ? baseQuery.OrderByDescending(i => i.PriceResidual ?? 0).ThenByDescending(i => i.SimilarityScore)
            : baseQuery.OrderByDescending(i => i.SimilarityScore);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new SegmentBoatDto(
                i.BoatListingId!.Value,
                i.BoatListing!.Title,
                i.BoatListing.Make,
                i.BoatListing.Model,
                i.BoatListing.Year,
                i.BoatListing.Price,
                i.BoatListing.LengthOverall,
                i.BoatListing.City,
                i.BoatListing.State,
                i.BoatListing.Latitude,
                i.BoatListing.Longitude,
                i.BoatListing.MainImageUrl,
                i.BoatListing.SourceUrl,
                i.SimilarityScore,
                i.PriceResidual,
                i.IsRepresentative))
            .ToListAsync(cancellationToken);

        return PagedResult<SegmentBoatDto>.Create(items, total, page, pageSize);
    }

    public async Task<BoatSegmentDto?> GetBoatSegmentAsync(
        int boatListingId,
        CancellationToken cancellationToken)
    {
        // Single indexed lookup on IsPrimary filtered index.
        var row = await _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.BoatListingId == boatListingId && i.IsPrimary && i.SemanticCluster != null)
            .Select(i => new
            {
                i.BoatListingId,
                i.SimilarityScore,
                i.PriceResidual,
                i.SemanticCluster!.ClusterId,
                i.SemanticCluster.Label,
                i.SemanticCluster.MarketCategory,
                i.SemanticCluster.Size,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null) return null;

        return new BoatSegmentDto(
            row.BoatListingId!.Value,
            row.ClusterId,
            row.Label,
            row.MarketCategory,
            row.Size,
            row.SimilarityScore,
            row.PriceResidual);
    }

    public async Task<IReadOnlyList<NearestNeighborDto>> GetNearestNeighborsAsync(
        int boatListingId,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit < 1) limit = 10;
        if (limit > 50) limit = 50;

        // Step 1: find the boat's primary cluster.
        var primary = await _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.BoatListingId == boatListingId && i.IsPrimary)
            .Select(i => new { i.SemanticClusterId, i.SemanticCluster!.ClusterId, i.SemanticCluster.Label })
            .FirstOrDefaultAsync(cancellationToken);

        if (primary is null)
        {
            return Array.Empty<NearestNeighborDto>();
        }

        // Step 2: pull neighbors from the same cluster, sorted by similarity.
        var sameCluster = await _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i =>
                i.SemanticClusterId == primary.SemanticClusterId &&
                i.BoatListingId != null &&
                i.BoatListingId != boatListingId &&
                i.BoatListing != null)
            .OrderByDescending(i => i.SimilarityScore)
            .Take(limit)
            .Select(i => new NearestNeighborDto(
                i.BoatListingId!.Value,
                i.BoatListing!.Title,
                i.BoatListing.Make,
                i.BoatListing.Model,
                i.BoatListing.Year,
                i.BoatListing.Price,
                i.BoatListing.LengthOverall,
                i.BoatListing.MainImageUrl,
                i.SimilarityScore,
                primary.ClusterId,
                primary.Label))
            .ToListAsync(cancellationToken);

        return sameCluster;
    }

    public async Task<IReadOnlyList<FavoriteSegmentDto>> GetFavoriteSegmentsAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var activeId = await GetActiveAnalysisIdAsync(cancellationToken);
        if (activeId is null) return Array.Empty<FavoriteSegmentDto>();

        // Favorites → their primary cluster items. We project only the
        // primitive cluster columns we need so SQL handles the join + filter,
        // then aggregate the per-favorite rows in memory. EF cannot translate
        // a DTO constructor projection inside GroupBy(...).Select(...) for
        // a positional record, so the group/count/DTO construction stays
        // client-side over the already-narrowed row set.
        var joined = await _db.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _db.SemanticClusterItems.AsNoTracking().Where(i => i.IsPrimary && i.SemanticCluster != null && i.SemanticCluster.SemanticAnalysisResultId == activeId),
                f => f.BoatListingId,
                i => i.BoatListingId,
                (f, i) => new
                {
                    ClusterPk = i.SemanticCluster!.Id,
                    i.SemanticCluster.ClusterId,
                    i.SemanticCluster.Label,
                    i.SemanticCluster.MarketCategory,
                    i.SemanticCluster.Size,
                    i.SemanticCluster.CentroidPriceP50,
                })
            .ToListAsync(cancellationToken);

        var rows = joined
            .GroupBy(x => new { x.ClusterPk, x.ClusterId, x.Label, x.MarketCategory, x.Size, x.CentroidPriceP50 })
            .Select(g => new FavoriteSegmentDto(
                g.Key.ClusterId,
                g.Key.Label,
                g.Key.MarketCategory,
                g.Count(),
                g.Key.Size,
                g.Key.CentroidPriceP50))
            .OrderByDescending(d => d.FavoriteCount)
            .ToList();

        return rows;
    }

    public async Task<IReadOnlyList<SegmentBoatDto>> GetFavoriteOutliersAsync(
        int userId,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit < 1) limit = 3;
        if (limit > 25) limit = 25;

        var activeId = await GetActiveAnalysisIdAsync(cancellationToken);
        if (activeId is null) return Array.Empty<SegmentBoatDto>();

        // The cluster pks the user's favorites live in.
        var favClusterIds = await _db.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _db.SemanticClusterItems.AsNoTracking().Where(i => i.IsPrimary && i.SemanticCluster!.SemanticAnalysisResultId == activeId),
                f => f.BoatListingId,
                i => i.BoatListingId,
                (f, i) => i.SemanticClusterId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (favClusterIds.Count == 0) return Array.Empty<SegmentBoatDto>();

        // Top underpriced boats across those clusters that are NOT the user's
        // own favorites — the rail surfaces discoveries, not their own picks.
        var ownedBoatIds = await _db.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.BoatListingId)
            .ToListAsync(cancellationToken);

        var outliers = await _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i =>
                favClusterIds.Contains(i.SemanticClusterId) &&
                i.IsPrimary &&
                i.PriceResidual > 0 &&
                i.BoatListingId != null &&
                !ownedBoatIds.Contains(i.BoatListingId!.Value) &&
                i.BoatListing != null)
            .OrderByDescending(i => i.PriceResidual)
            .Take(limit)
            .Select(i => new SegmentBoatDto(
                i.BoatListingId!.Value,
                i.BoatListing!.Title,
                i.BoatListing.Make,
                i.BoatListing.Model,
                i.BoatListing.Year,
                i.BoatListing.Price,
                i.BoatListing.LengthOverall,
                i.BoatListing.City,
                i.BoatListing.State,
                i.BoatListing.Latitude,
                i.BoatListing.Longitude,
                i.BoatListing.MainImageUrl,
                i.BoatListing.SourceUrl,
                i.SimilarityScore,
                i.PriceResidual,
                i.IsRepresentative))
            .ToListAsync(cancellationToken);

        return outliers;
    }

    public async Task<ReclusterResponse> TriggerReclusterAsync(
        ReclusterRequest request,
        string? aspNetUserId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Idempotency key folds in user + every clustering input so distinct
        // configs produce distinct runs but identical configs from the same
        // admin within the TTL collapse to one run.
        var payloadJson = JsonSerializer.Serialize(request);
        var keyHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payloadJson)));
        var idempotencyKey = $"marketmap:recluster:{aspNetUserId ?? "anonymous"}:{keyHash[..16]}";

        var result = await _idempotency.RunOnceAsync(
            idempotencyKey,
            async ct =>
            {
                var analysisId = $"recluster_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..8]}";

                var audit = new SemanticConfigChangeAudit
                {
                    UserId = aspNetUserId,
                    ChangeType = "Recluster",
                    PayloadJson = payloadJson,
                    ResultingAnalysisId = analysisId,
                    Success = true,
                    CreatedAt = DateTime.UtcNow,
                };
                _db.SemanticConfigChangeAudits.Add(audit);
                await _db.SaveChangesAsync(ct);

                // Enqueue the Market Map recluster job. Algorithm + weights +
                // threshold + seed are all carried through as explicit
                // snake_case keys (see TriggerMarketMapReclusterAsync), which
                // the Python side now reads in clustering_api.execute_semantic_clustering.
                _backgroundJobs.Enqueue<SemanticAnalysisTriggerJob>(
                    j => j.TriggerMarketMapReclusterAsync(
                        request.Algorithm.ToWire(),
                        request.MinClusterSize,
                        request.MaxClusters,
                        request.SimilarityThreshold,
                        request.SemanticWeight,
                        request.MarketWeight,
                        request.EnableOutlierDetection,
                        request.RandomSeed,
                        request.MaxListings));

                _logger.LogInformation(
                    "Recluster triggered: analysis={Analysis} audit={Audit} algorithm={Algorithm} user={User}",
                    analysisId, audit.Id, request.Algorithm, aspNetUserId ?? "(system)");

                // Slice 7: tell the cluster admin UI a recluster is in flight.
                // Best-effort — broadcast failure must not roll back the
                // already-enqueued Hangfire job.
                try
                {
                    await _broadcaster.BroadcastClusteringStartedAsync(
                        analysisId,
                        request.Algorithm.ToWire(),
                        aspNetUserId,
                        ct);
                }
                catch (Exception broadcastEx)
                {
                    _logger.LogWarning(broadcastEx,
                        "ClusteringStarted broadcast failed for analysis {AnalysisId}", analysisId);
                }

                return new ReclusterResponse(analysisId, audit.Id, AlreadyRunning: false);
            },
            ReclusterIdempotencyTtl,
            cancellationToken);

        return result.Value with { AlreadyRunning = !result.WasFirstRun };
    }

    // ---- Helpers ----

    private async Task<int?> GetActiveAnalysisIdAsync(CancellationToken ct)
    {
        return await _db.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.IsActiveAnalysis && r.AnalysisType == SemanticAnalysisType.Clustering)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<List<SegmentBoatDto>> LoadSegmentBoatsAsync(int clusterId, CancellationToken ct)
    {
        return await _db.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.SemanticClusterId == clusterId && i.BoatListingId != null && i.BoatListing != null)
            .OrderByDescending(i => i.SimilarityScore)
            .Select(i => new SegmentBoatDto(
                i.BoatListingId!.Value,
                i.BoatListing!.Title,
                i.BoatListing.Make,
                i.BoatListing.Model,
                i.BoatListing.Year,
                i.BoatListing.Price,
                i.BoatListing.LengthOverall,
                i.BoatListing.City,
                i.BoatListing.State,
                i.BoatListing.Latitude,
                i.BoatListing.Longitude,
                i.BoatListing.MainImageUrl,
                i.BoatListing.SourceUrl,
                i.SimilarityScore,
                i.PriceResidual,
                i.IsRepresentative))
            .ToListAsync(ct);
    }

    private static IReadOnlyList<string> ParseKeyThemes(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return Array.Empty<string>();
        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static SegmentDistributionsDto BuildDistributions(IReadOnlyList<SegmentBoatDto> boats)
    {
        return new SegmentDistributionsDto(
            BuildNumericHistogram(boats.Select(b => (double?)b.Price).Where(p => p.HasValue && p > 0).Select(p => p!.Value), bucketCount: 8, label: p => $"${p / 1000:F0}k"),
            BuildNumericHistogram(boats.Where(b => b.Year is > 0).Select(b => (double)b.Year!.Value), bucketCount: 8, label: y => ((int)y).ToString()),
            BuildNumericHistogram(boats.Select(b => (double?)b.LengthFt).Where(l => l.HasValue && l > 0).Select(l => l!.Value), bucketCount: 8, label: l => $"{l:F0} ft"),
            BuildCategoryHistogram(boats.Select(b => string.IsNullOrWhiteSpace(b.State) ? "Unknown" : b.State!), topN: 10));
    }

    private static IReadOnlyList<DistributionBucketDto> BuildNumericHistogram(
        IEnumerable<double> values,
        int bucketCount,
        Func<double, string> label)
    {
        var list = values.ToList();
        if (list.Count == 0) return Array.Empty<DistributionBucketDto>();

        var min = list.Min();
        var max = list.Max();
        if (Math.Abs(max - min) < 1e-9)
        {
            return new[] { new DistributionBucketDto(label(min), (decimal)min, (decimal)max, list.Count) };
        }

        var bucketWidth = (max - min) / bucketCount;
        var buckets = Enumerable.Range(0, bucketCount)
            .Select(i =>
            {
                var binStart = min + i * bucketWidth;
                var binEnd = (i == bucketCount - 1) ? max : min + (i + 1) * bucketWidth;
                var count = list.Count(v => v >= binStart && (i == bucketCount - 1 ? v <= binEnd : v < binEnd));
                return new DistributionBucketDto(label(binStart), (decimal)binStart, (decimal)binEnd, count);
            })
            .ToList();

        return buckets;
    }

    private static IReadOnlyList<DistributionBucketDto> BuildCategoryHistogram(IEnumerable<string> values, int topN)
    {
        return values
            .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DistributionBucketDto(g.Key, null, null, g.Count()))
            .OrderByDescending(b => b.Count)
            .Take(topN)
            .ToList();
    }
}
