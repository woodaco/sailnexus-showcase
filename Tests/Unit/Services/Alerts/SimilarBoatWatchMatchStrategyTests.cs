using System.Text.Json;
using Moq;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services;
using SailNexus.Services.Alerts;
using SailNexus.Services.Semantic;
using SailNexus.Services.Alerts.Matchers;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Alerts;

/// <summary>
/// Tests for the ClusterSeed branch of <see cref="SimilarBoatWatchMatchStrategy"/>.
///
/// Covers the two critical paths:
///  1. Cluster exists and has boat-linked items — matcher feeds those boats
///     into the semantic similarity scorer (real seed, not empty).
///  2. Cluster does not exist yet (clustering hasn't run) — matcher marks
///     the subscription's <see cref="AlertSubscription.SeedStatus"/> as
///     <c>"seed-pending"</c>, writes an audit row, and emits no events.
/// </summary>
public class SimilarBoatWatchMatchStrategyTests : TestBase
{
    // T-0688: split ISemanticRecommendationClient — strategy now takes ISemanticSearchClient.
    private readonly Mock<ISemanticSearchClient> _semanticClient = new();
    private readonly Mock<ISubscriptionEnforcementService> _enforcement = new();
    private readonly Mock<ILogger<SimilarBoatWatchMatchStrategy>> _logger = new();
    private readonly SimilarBoatWatchMatchStrategy _sut;

    public SimilarBoatWatchMatchStrategyTests()
    {
        _enforcement
            .Setup(e => e.CanUseAIFeaturesAsync(It.IsAny<int>()))
            .ReturnsAsync(true);

        _sut = new SimilarBoatWatchMatchStrategy(
            DbContext,
            _semanticClient.Object,
            _enforcement.Object,
            _logger.Object);
    }

    [Fact]
    public async Task ClusterSeed_ClusterMissing_MarksSeedPendingAndReturnsNoEvents()
    {
        // Arrange — a new listing event and an active SimilarBoatWatch sub pointing
        // at a cluster id that does not exist in the database.
        var newBoat = CreateBoat(id: 100, title: "Freshly-scraped Beneteau");
        DbContext.BoatListings.Add(newBoat);

        var sub = CreateClusterSeedSubscription(subId: 1, userId: 42, semanticClusterId: 9999);
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingCreated,
            BoatListingId = newBoat.Id,
            OccurredAt = DateTime.UtcNow
        };

        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // MarkSeedPendingAsync intentionally does NOT commit — the host runner
        // commits the whole batch. Flush here so the test can assert on the
        // persisted state of both the subscription and the audit row.
        await DbContext.SaveChangesAsync();

        // Assert — no events, seed-pending marker, audit row, no semantic call.
        Assert.True(events.Count == 0,
            $"Expected zero notification events when target cluster is missing, got {events.Count}.");

        var reloaded = await DbContext.AlertSubscriptions.FindAsync(sub.Id);
        Assert.NotNull(reloaded);
        Assert.True(reloaded!.SeedStatus == "seed-pending",
            $"Expected SeedStatus to be marked 'seed-pending' when cluster is missing, got '{reloaded.SeedStatus ?? "<null>"}'.");

        var audit = DbContext.AlertSubscriptionAudits.SingleOrDefault(a => a.AlertSubscriptionId == sub.Id);
        Assert.True(audit is not null,
            $"Expected exactly one audit row for subscription {sub.Id} after seed-pending marker, found none.");
        Assert.True(audit!.ChangeType == "seed_pending",
            $"Audit ChangeType should be 'seed_pending', got '{audit.ChangeType}'.");
        Assert.True(audit.Reason == "cluster_not_yet_computed",
            $"Audit Reason should be 'cluster_not_yet_computed', got '{audit.Reason}'.");

        _semanticClient.Verify(
            c => c.BatchSimilarSearchAsync(It.IsAny<List<PythonBatchSimilarQuery>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ClusterSeed_ClusterExistsWithBoats_FeedsRealSeedBoatsIntoScorer()
    {
        // Arrange — a cluster row, one representative boat-linked cluster item,
        // and the incoming new listing that the semantic scorer will rank above
        // the default threshold.
        var seedBoat = CreateBoat(id: 200, title: "Seed Catalina 30");
        var newBoat = CreateBoat(id: 201, title: "Similar Catalina 30");
        DbContext.BoatListings.AddRange(seedBoat, newBoat);

        var cluster = new SemanticCluster
        {
            Id = 77,
            ClusterId = "cluster-77",
            CoherenceScore = 0.9m,
            CreatedAt = DateTime.UtcNow.AddHours(-1)
        };
        DbContext.SemanticClusters.Add(cluster);

        DbContext.SemanticClusterItems.Add(new SemanticClusterItem
        {
            SemanticClusterId = cluster.Id,
            BoatListingId = seedBoat.Id,
            IsRepresentative = true,
            SimilarityScore = 0.95m,
            ItemTitle = seedBoat.Title
        });

        var sub = CreateClusterSeedSubscription(subId: 2, userId: 42, semanticClusterId: cluster.Id);
        sub.SeedStatus = "seed-pending"; // simulate a previously-stale marker we expect to be cleared
        DbContext.AlertSubscriptions.Add(sub);
        await DbContext.SaveChangesAsync();

        // Semantic scorer: return the new listing as a high-similarity hit against
        // the seed boat text.
        _semanticClient
            .Setup(c => c.BatchSimilarSearchAsync(
                It.IsAny<List<PythonBatchSimilarQuery>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PythonBatchSimilarResult>
            {
                new()
                {
                    Success = true,
                    QueryText = "Seed Catalina 30",
                    Results = new List<PythonSearchResultItem>
                    {
                        new() { BoatId = newBoat.Id, SimilarityScore = 0.92m, Title = newBoat.Title }
                    }
                }
            });

        var evt = new CatalogDomainEvent
        {
            EventType = CatalogEventType.ListingCreated,
            BoatListingId = newBoat.Id,
            OccurredAt = DateTime.UtcNow
        };

        // Act
        var events = await _sut.MatchAsync(evt, CancellationToken.None);

        // Assert — one notification event produced, seed-pending cleared, scorer was invoked
        // with a query built from the real cluster seed boat (not the empty list the
        // old ClusterSeed fallback would have produced).
        Assert.True(events.Count == 1,
            $"Expected exactly one match event for the new boat above similarity threshold, got {events.Count}.");

        var reloaded = await DbContext.AlertSubscriptions.FindAsync(sub.Id);
        Assert.NotNull(reloaded);
        Assert.True(reloaded!.SeedStatus is null,
            $"Expected stale 'seed-pending' marker to be cleared after a successful match, but SeedStatus is '{reloaded.SeedStatus}'.");

        _semanticClient.Verify(
            c => c.BatchSimilarSearchAsync(
                It.Is<List<PythonBatchSimilarQuery>>(queries =>
                    queries.Count == 1 && queries[0].QueryText.Contains("Catalina")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ---- helpers ----

    private static BoatListing CreateBoat(int id, string title) => new()
    {
        Id = id,
        Title = title,
        SourceUrl = $"https://example.com/boats/{id}",
        Source = "Test",
        Make = "Catalina",
        Model = "30",
        Year = 1985,
        BoatType = "Sailboat",
        IsActive = true,
        IsDeleted = false
    };

    private static AlertSubscription CreateClusterSeedSubscription(int subId, int userId, int semanticClusterId)
    {
        var criteria = new SimilarBoatWatchCriteria
        {
            Seed = new ClusterSeed { SemanticClusterId = semanticClusterId },
            SimilarityThreshold = 0.7m,
            MaxMatchesPerEvent = 10
        };

        return new AlertSubscription
        {
            Id = subId,
            UserId = userId,
            Kind = AlertSubscriptionKind.SimilarBoatWatch,
            IsActive = true,
            CriteriaJson = JsonSerializer.Serialize(criteria, CriteriaSerializer.Options),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }
}
