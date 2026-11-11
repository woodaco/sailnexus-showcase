using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Clusters;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic.Sub;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Semantic;

/// <summary>
/// Unit tests for <see cref="ClusterMutationService.RelabelAsync"/>. Covers
/// the audit-write contract and the read-back invariant.
/// </summary>
public sealed class ClusterMutationServiceTests : TestBase
{
    private readonly ClusterMutationService _sut;
    private readonly ClusterAdminService _read;

    public ClusterMutationServiceTests()
    {
        _read = new ClusterAdminService(DbContext, Mock.Of<ILogger<ClusterAdminService>>());
        var analysisRepo = new SailNexus.Repositories.Concrete.SemanticAnalysisRepository(DbContext);
        _sut = new ClusterMutationService(
            DbContext, _read, analysisRepo, Mock.Of<ILogger<ClusterMutationService>>());
    }

    [Fact]
    public async Task Relabel_PersistsNewLabel_AndWritesAudit()
    {
        var analysis = new SemanticAnalysisResult
        {
            AnalysisType = SemanticAnalysisType.Clustering,
            IsActiveAnalysis = true,
            AnalysisId = "test-analysis",
            CreatedAt = DateTime.UtcNow,
        };
        DbContext.SemanticAnalysisResults.Add(analysis);
        await DbContext.SaveChangesAsync();

        var cluster = new SemanticCluster
        {
            SemanticAnalysisResultId = analysis.Id,
            ClusterId = "py-1",
            Label = "Old Label",
            Size = 7,
            CoherenceScore = 0.8m,
            ClusterKey = "test-cluster",
            AlgorithmUsed = "semantic_hybrid",
        };
        DbContext.SemanticClusters.Add(cluster);
        await DbContext.SaveChangesAsync();

        var detail = await _sut.RelabelAsync(
            "test-cluster",
            new RelabelRequest("New Label", "Better description", "theme1, theme2"),
            "admin-user-1");

        Assert.NotNull(detail);
        Assert.Equal("New Label", detail!.Summary.Label);
        Assert.Equal("Better description", detail.Description);
        Assert.Equal("theme1, theme2", detail.KeyThemes);

        // Audit row written
        var audit = Assert.Single(DbContext.ClusterOperationAudits);
        Assert.Equal("relabel", audit.Operation);
        Assert.Equal("admin-user-1", audit.ActorUserId);
        Assert.Equal(analysis.Id, audit.AnalysisResultId);
        Assert.Equal("test-cluster", audit.ClusterKeyBefore);
        Assert.Equal("test-cluster", audit.ClusterKeyAfter);
        Assert.Equal(7, audit.ItemsAffected);
        Assert.Contains("Old Label", audit.PayloadJson);
        Assert.Contains("New Label", audit.PayloadJson);
    }

    [Fact]
    public async Task Relabel_NonExistentCluster_ReturnsNull()
    {
        var analysis = new SemanticAnalysisResult
        {
            AnalysisType = SemanticAnalysisType.Clustering,
            IsActiveAnalysis = true,
            AnalysisId = "test-analysis",
            CreatedAt = DateTime.UtcNow,
        };
        DbContext.SemanticAnalysisResults.Add(analysis);
        await DbContext.SaveChangesAsync();

        var detail = await _sut.RelabelAsync(
            "does-not-exist",
            new RelabelRequest("Anything", null, null),
            "admin-user-1");

        Assert.Null(detail);
        Assert.Empty(DbContext.ClusterOperationAudits);
    }

    [Fact]
    public async Task Relabel_EmptyLabel_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.RelabelAsync("any", new RelabelRequest("", null, null), "admin"));
    }
}
