using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Repositories.Abstract;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for the cluster-membership bonus on the recommendation
/// similarity score (Slice 9). Tests target the pure static helper so they
/// don't have to spin up the full similarity manager.
///
/// T-0688 Wave E migrated this from the RecommendationManager god-class
/// to RecommendationSimilarityHelpers (accessible from the unit test
/// assembly via InternalsVisibleTo on SailNexus.csproj).
/// </summary>
public sealed class ClusterMembershipBonusTests
{
    [Fact]
    public void SameCluster_ReturnsFullBonus()
    {
        var map = new Dictionary<int, ClusterMembership>
        {
            [1] = new("cruisers-blue-water", null),
            [2] = new("cruisers-blue-water", null),
        };

        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, map);
        Assert.Equal(1.0m, bonus);
    }

    [Fact]
    public void SiblingCluster_SameParent_ReturnsHalfBonus()
    {
        var map = new Dictionary<int, ClusterMembership>
        {
            [1] = new("cruisers-blue-water-v2", "cruisers-blue-water"),
            [2] = new("cruisers-coastal-v2", "cruisers-blue-water"),
        };

        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, map);
        Assert.Equal(0.5m, bonus);
    }

    [Fact]
    public void DifferentClusters_NoSharedParent_ReturnsZero()
    {
        var map = new Dictionary<int, ClusterMembership>
        {
            [1] = new("cruisers", "cruisers-root"),
            [2] = new("racers", "racers-root"),
        };

        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, map);
        Assert.Equal(0m, bonus);
    }

    [Fact]
    public void MissingMembership_ReturnsZero()
    {
        var map = new Dictionary<int, ClusterMembership>
        {
            [1] = new("cruisers", null),
        };

        // Boat 2 not in the map (e.g. never indexed / outside active analysis)
        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, map);
        Assert.Equal(0m, bonus);
    }

    [Fact]
    public void NullMembership_ReturnsZero()
    {
        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, null);
        Assert.Equal(0m, bonus);
    }

    [Fact]
    public void SiblingCheck_RequiresNonEmptyParent()
    {
        var map = new Dictionary<int, ClusterMembership>
        {
            // Two clusters with no parent — must not count as siblings
            [1] = new("a", null),
            [2] = new("b", null),
        };

        var bonus = RecommendationSimilarityHelpers.CalculateClusterMembershipSimilarity(1, 2, map);
        Assert.Equal(0m, bonus);
    }
}
