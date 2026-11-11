using SailNexus.Models.Listings;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Seeds a clustering analysis over the listings the boat seeder wrote, so
/// the admin cluster pages (/admin/clusters/*), the public segment
/// endpoints (/api/clusters/*) and the market map have data without the
/// real clustering job — that job needs Qdrant embeddings plus an LLM for
/// labels and never runs inside the E2E stack.
///
/// Two <see cref="SemanticAnalysisResult"/> rows are written: an older,
/// superseded run and the active one (the filtered unique index allows a
/// single active Clustering row). Listings are bucketed by price band into
/// three real clusters plus one outlier cluster, mirroring the shape the
/// production pipeline produces, with the per-item scores the quality
/// histograms and member sorts read.
/// </summary>
public sealed class E2EClusterSeeder : IE2EPartialSeeder
{
    public int Order => 250;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.AdminAnalytics,
    };

    public const string ActiveAnalysisId = "e2e-clustering-active";
    public const string SupersededAnalysisId = "e2e-clustering-superseded";
    public const string Algorithm = "hdbscan";

    private sealed record Band(
        string Key,
        string Label,
        string Description,
        string MarketCategory,
        string KeyThemes,
        decimal Coherence,
        decimal Silhouette,
        bool IsOutlier,
        Func<BoatListing, bool> Match);

    // Order matters: the first matching band wins. The outlier band catches
    // vintage hulls so the admin overview has a non-zero outlier count.
    private static readonly Band[] Bands =
    [
        new("e2e-vintage-outliers", "Vintage outliers",
            "Pre-1990 hulls the model could not place in a segment",
            "Classic", "vintage, project, classic",
            0.31m, 0.05m, true, l => l.Year is < 1990),
        new("e2e-value-classics", "Value classics",
            "Entry-level cruisers under six figures",
            "Cruiser", "budget, coastal, first boat",
            0.74m, 0.42m, false, l => l.Price < 90_000m),
        new("e2e-mid-market-cruisers", "Mid-market production cruisers",
            "Production cruisers in the 90k–200k band",
            "Cruiser", "production, coastal cruising, family",
            0.81m, 0.55m, false, l => l.Price < 200_000m),
        new("e2e-premium-bluewater", "Premium bluewater yachts",
            "Recent bluewater-capable yachts above 200k",
            "Bluewater", "offshore, passagemaking, premium",
            0.78m, 0.49m, false, _ => true),
    ];

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        var listings = ctx.GetCarry<BoatListing[]>(E2EBoatListingSeeder.CarryBoatList)
            .Where(l => l.IsActive && !l.IsDeleted)
            .OrderBy(l => l.Id)
            .ToArray();
        var now = ctx.Builder.UtcNow;

        // Superseded run: same bands, a slice of the listings, created two
        // days ago. Gives the analyses page a second row and the active
        // clusters a lineage origin.
        var superseded = new SemanticAnalysisResult
        {
            AnalysisId = SupersededAnalysisId,
            AnalysisType = SemanticAnalysisType.Clustering,
            Origin = AnalysisOrigin.AnalyzeAllManual,
            IsActiveAnalysis = false,
            ConfidenceScore = 0.71m,
            ProcessingTimeMs = 4_200,
            ComponentsUsed = "embeddings,hdbscan",
            InsightsSummary = "Superseded E2E clustering run",
            Success = true,
            ValidationStatus = "validated",
            IdempotencyKey = SupersededAnalysisId,
            CreatedAt = now.AddDays(-2),
            CreatedDate = now.AddDays(-2),
        };
        ctx.Db.SemanticAnalysisResults.Add(superseded);
        await ctx.Db.SaveChangesAsync(ct);

        var supersededClusters = BuildClusters(superseded.Id, listings.Take(listings.Length / 2).ToArray(),
            now.AddDays(-2), lineageOriginAnalysisId: null, primaryAssignment: false);
        ctx.Db.SemanticClusters.AddRange(supersededClusters);
        await ctx.Db.SaveChangesAsync(ct);

        var active = new SemanticAnalysisResult
        {
            AnalysisId = ActiveAnalysisId,
            AnalysisType = SemanticAnalysisType.Clustering,
            Origin = AnalysisOrigin.AnalyzeAllManual,
            IsActiveAnalysis = true,
            ConfidenceScore = 0.78m,
            ProcessingTimeMs = 5_100,
            ComponentsUsed = "embeddings,hdbscan",
            InsightsSummary = "Active E2E clustering run",
            Success = true,
            ValidationStatus = "validated",
            IdempotencyKey = ActiveAnalysisId,
            CreatedAt = now.AddHours(-1),
            CreatedDate = now.AddHours(-1),
        };
        ctx.Db.SemanticAnalysisResults.Add(active);
        await ctx.Db.SaveChangesAsync(ct);

        var activeClusters = BuildClusters(active.Id, listings, now.AddHours(-1),
            lineageOriginAnalysisId: superseded.Id, primaryAssignment: true);
        ctx.Db.SemanticClusters.AddRange(activeClusters);
        await ctx.Db.SaveChangesAsync(ct);

        ctx.Carry[CarryActiveAnalysisId] = active.Id;
    }

    /// <summary>Carry-bag key for the active analysis's row id.</summary>
    public const string CarryActiveAnalysisId = "E2E:ActiveClusterAnalysisId";

    private static List<SemanticCluster> BuildClusters(
        int analysisResultId,
        BoatListing[] listings,
        DateTime createdAt,
        int? lineageOriginAnalysisId,
        bool primaryAssignment)
    {
        var clusters = new List<SemanticCluster>();
        var assigned = new HashSet<int>();

        foreach (var band in Bands)
        {
            var members = listings
                .Where(l => !assigned.Contains(l.Id) && band.Match(l))
                .OrderByDescending(l => l.Price)
                .ToArray();
            foreach (var m in members) assigned.Add(m.Id);

            var prices = members.Select(m => m.Price).OrderBy(p => p).ToArray();
            var p50 = Percentile(prices, 0.5m);

            var cluster = new SemanticCluster
            {
                SemanticAnalysisResultId = analysisResultId,
                ClusterId = $"{band.Key}:{analysisResultId}",
                ClusterKey = band.Key,
                Label = band.Label,
                Description = band.Description,
                Size = members.Length,
                CoherenceScore = band.Coherence,
                SilhouetteScore = band.Silhouette,
                AlgorithmUsed = Algorithm,
                MarketCategory = band.MarketCategory,
                KeyThemes = band.KeyThemes,
                IsOutlier = band.IsOutlier,
                AveragePriceFrom = prices.Length > 0 ? prices[0] : null,
                AveragePriceTo = prices.Length > 0 ? prices[^1] : null,
                CentroidPriceP10 = Percentile(prices, 0.1m),
                CentroidPriceP50 = p50,
                CentroidPriceP90 = Percentile(prices, 0.9m),
                Version = 1,
                LineageOriginAnalysisId = lineageOriginAnalysisId,
                CreatedAt = createdAt,
                RepresentativeItemsJson = System.Text.Json.JsonSerializer.Serialize(
                    members.Take(3).Select(m => new { m.Id, m.Title })),
            };

            for (var i = 0; i < members.Length; i++)
            {
                var m = members[i];
                // Deterministic, spread scores so histograms have more than
                // one populated bucket and member sorts are stable.
                var similarity = Math.Round(0.93m - 0.06m * i, 2);
                var distance = Math.Round(0.08m + 0.07m * i, 4);
                cluster.Items.Add(new SemanticClusterItem
                {
                    BoatListingId = m.Id,
                    ExternalItemId = m.ExternalListingId,
                    ItemTitle = m.Title,
                    ItemUrl = m.SourceUrl,
                    ItemType = "BoatListing",
                    SimilarityScore = similarity,
                    DistanceFromCentroid = distance,
                    PriceResidual = p50.HasValue ? m.Price - p50.Value : null,
                    IsRepresentative = i == 0,
                    // IsPrimary is the boat's canonical cluster pointer
                    // (one row per boat, in the active analysis), not
                    // "representative of its cluster" — every member of
                    // an active cluster is primary, superseded rows never.
                    IsPrimary = primaryAssignment,
                    QualityScore = Math.Round(similarity * 0.9m, 2),
                    ClusterWeight = 1.0m,
                    IsOutlier = false,
                    AddedDate = createdAt,
                    CreatedAt = createdAt,
                    UpdatedAt = createdAt,
                });
            }

            clusters.Add(cluster);
        }

        return clusters;
    }

    private static decimal? Percentile(decimal[] sorted, decimal p)
    {
        if (sorted.Length == 0) return null;
        if (sorted.Length == 1) return sorted[0];
        var rank = p * (sorted.Length - 1);
        var lo = (int)Math.Floor(rank);
        var hi = Math.Min(lo + 1, sorted.Length - 1);
        var frac = rank - lo;
        return Math.Round(sorted[lo] + (sorted[hi] - sorted[lo]) * frac, 2);
    }
}
