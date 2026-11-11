using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic.Sub;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Semantic;

/// <summary>
/// Unit tests for <see cref="ClusterLineageAssigner"/>. Covers the three
/// critical guarantees: high-overlap inheritance, low-overlap birth, and
/// deterministic born-key generation.
/// </summary>
public sealed class ClusterLineageAssignerTests : TestBase
{
    private readonly ClusterLineageAssigner _sut;

    public ClusterLineageAssignerTests()
    {
        _sut = new ClusterLineageAssigner(DbContext, Mock.Of<ILogger<ClusterLineageAssigner>>());
    }

    [Fact]
    public async Task AssignLineage_NewCluster_WithHighOverlap_InheritsPriorKey()
    {
        var prior = await SeedAnalysisAsync(isActive: true, algorithm: "semantic_hybrid");
        await SeedClusterAsync(prior.Id, key: "cruisers-blue-water", boatIds: new[] { 1, 2, 3, 4, 5 });

        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "semantic_hybrid");
        // 4 of 5 prior members carry over → Jaccard = 4/6 = 0.667 (> 0.4)
        var freshCluster = await SeedClusterAsync(fresh.Id, key: "", boatIds: new[] { 1, 2, 3, 4, 99 });

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(freshCluster).ReloadAsync();
        Assert.Equal("cruisers-blue-water", freshCluster.ClusterKey);
        Assert.Equal("cruisers-blue-water", freshCluster.ParentClusterKey);
        Assert.Equal(prior.Id, freshCluster.LineageOriginAnalysisId);
    }

    [Fact]
    public async Task AssignLineage_NewCluster_WithLowOverlap_GetsBornKey()
    {
        var prior = await SeedAnalysisAsync(isActive: true, algorithm: "kmeans");
        await SeedClusterAsync(prior.Id, key: "racers-bulb-keel", boatIds: new[] { 10, 11, 12, 13, 14 });

        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "kmeans");
        // Zero overlap → Jaccard = 0 → must NOT inherit.
        var freshCluster = await SeedClusterAsync(fresh.Id, key: "", label: "Daysailers Coastal", boatIds: new[] { 100, 101, 102 });

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(freshCluster).ReloadAsync();
        Assert.NotEqual("racers-bulb-keel", freshCluster.ClusterKey);
        Assert.Null(freshCluster.ParentClusterKey);
        Assert.Equal(fresh.Id, freshCluster.LineageOriginAnalysisId);
        Assert.StartsWith("daysailers-coastal-a", freshCluster.ClusterKey);
    }

    [Fact]
    public async Task AssignLineage_BelowThreshold_DoesNotInherit()
    {
        var prior = await SeedAnalysisAsync(isActive: true, algorithm: "dbscan");
        await SeedClusterAsync(prior.Id, key: "shared-mid-range", boatIds: new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });

        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "dbscan");
        // 3 overlap of 10+5 = 15-3 = 12 union → Jaccard = 3/12 = 0.25 (< 0.4)
        var freshCluster = await SeedClusterAsync(fresh.Id, key: "", boatIds: new[] { 1, 2, 3, 100, 101 });

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(freshCluster).ReloadAsync();
        Assert.NotEqual("shared-mid-range", freshCluster.ClusterKey);
        Assert.Null(freshCluster.ParentClusterKey);
    }

    [Fact]
    public async Task AssignLineage_TwoNewClustersCompete_ForSamePrior_StrongestWins()
    {
        var prior = await SeedAnalysisAsync(isActive: true, algorithm: "semantic_hybrid");
        await SeedClusterAsync(prior.Id, key: "popular", boatIds: new[] { 1, 2, 3, 4, 5, 6 });

        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "semantic_hybrid");
        // weak match: 2 overlap, 6+3-2 = 7 union → Jaccard ≈ 0.286 → below threshold
        // strong match: 5 overlap, 6+5-5 = 6 union → Jaccard ≈ 0.833 → above threshold
        var weak = await SeedClusterAsync(fresh.Id, key: "", label: "Weak", boatIds: new[] { 1, 2, 99 });
        var strong = await SeedClusterAsync(fresh.Id, key: "", label: "Strong", boatIds: new[] { 1, 2, 3, 4, 5 });

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(weak).ReloadAsync();
        await DbContext.Entry(strong).ReloadAsync();
        Assert.Equal("popular", strong.ClusterKey);
        Assert.NotEqual("popular", weak.ClusterKey);
    }

    [Fact]
    public async Task AssignLineage_BornKeysAreUniqueWithinAnalysis()
    {
        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "kmeans");
        // Two clusters with the same label should still get distinct keys
        // because the analysis-id + sequence suffix differs.
        var a = await SeedClusterAsync(fresh.Id, key: "", label: "Mid Range", boatIds: new[] { 1, 2, 3 });
        var b = await SeedClusterAsync(fresh.Id, key: "", label: "Mid Range", boatIds: new[] { 4, 5, 6 });

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(a).ReloadAsync();
        await DbContext.Entry(b).ReloadAsync();
        Assert.NotEqual(a.ClusterKey, b.ClusterKey);
        Assert.StartsWith("mid-range-a", a.ClusterKey);
        Assert.StartsWith("mid-range-a", b.ClusterKey);
    }

    [Fact]
    public async Task AssignLineage_EmptyCluster_IsSkippedSilently()
    {
        var fresh = await SeedAnalysisAsync(isActive: false, algorithm: "kmeans");
        var empty = await SeedClusterAsync(fresh.Id, key: "", label: "Empty", boatIds: Array.Empty<int>());

        await _sut.AssignLineageAsync(fresh.Id);

        await DbContext.Entry(empty).ReloadAsync();
        // Even an empty cluster gets a born key — never left with "".
        Assert.False(string.IsNullOrEmpty(empty.ClusterKey));
    }

    [Theory]
    [InlineData("Cruisers / Blue Water", "cruisers-blue-water")]
    [InlineData("  Racers !! Bulb Keel  ", "racers-bulb-keel")]
    [InlineData("Daysailers — Coastal", "daysailers-coastal")]
    [InlineData("", "")]
    public void Slugify_ProducesExpectedKey(string input, string expected)
    {
        Assert.Equal(expected, ClusterKeyFactory.Slugify(input));
    }

    private async Task<SemanticAnalysisResult> SeedAnalysisAsync(bool isActive, string algorithm)
    {
        var row = new SemanticAnalysisResult
        {
            AnalysisType = SemanticAnalysisType.Clustering,
            IsActiveAnalysis = isActive,
            AnalysisId = $"test-{Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow,
        };
        DbContext.SemanticAnalysisResults.Add(row);
        await DbContext.SaveChangesAsync();
        return row;
    }

    private async Task<SemanticCluster> SeedClusterAsync(
        int analysisId,
        string key,
        IReadOnlyList<int> boatIds,
        string label = "Test Cluster",
        string algorithm = "semantic_hybrid")
    {
        var cluster = new SemanticCluster
        {
            SemanticAnalysisResultId = analysisId,
            ClusterId = $"py-{Guid.NewGuid():N}",
            Label = label,
            Size = boatIds.Count,
            CoherenceScore = 0.8m,
            AlgorithmUsed = algorithm,
            ClusterKey = key,
            LineageOriginAnalysisId = string.IsNullOrEmpty(key) ? null : analysisId,
        };
        DbContext.SemanticClusters.Add(cluster);
        await DbContext.SaveChangesAsync();

        foreach (var boatId in boatIds)
        {
            DbContext.SemanticClusterItems.Add(new SemanticClusterItem
            {
                SemanticClusterId = cluster.Id,
                BoatListingId = boatId,
                ItemTitle = $"Boat {boatId}",
                ItemType = "member",
                SimilarityScore = 0.9m,
            });
        }
        await DbContext.SaveChangesAsync();
        return cluster;
    }
}
