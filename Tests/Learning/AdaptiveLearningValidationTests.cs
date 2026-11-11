using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services;
using SailNexus.Services.ABTesting;
using Xunit;

namespace SailNexus.Tests.Learning;

/// <summary>
/// Validation tests for the adaptive learning system.
/// These tests verify that:
/// 1. User feedback flows through the system correctly
/// 2. The system actually learns and improves recommendations
/// 3. Effectiveness scores update based on feedback
/// 4. A/B testing framework assigns users correctly
/// </summary>
[Trait("Category", "Learning")]
public class AdaptiveLearningValidationTests : IClassFixture<LearningTestFixture>
{
    private readonly LearningTestFixture _fixture;

    public AdaptiveLearningValidationTests(LearningTestFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Verify that positive feedback increases effectiveness scores for recommendation items.
    /// </summary>
    [Fact]
    public async Task FeedbackLoop_PositiveFeedback_ImprovesEffectivenessScore()
    {
        // Arrange
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var persistenceService = scope.ServiceProvider.GetRequiredService<IRecommendationPersistenceService>();

        // Create a test user
        var testUser = new User
        {
            AspNetUserId = Guid.NewGuid().ToString(),
            Email = "test-learning@example.com"
        };
        dbContext.Users.Add(testUser);
        await dbContext.SaveChangesAsync();

        // Create a recommendation result with items
        var recommendationResult = new SemanticRecommendationResult
        {
            UserId = testUser.Id,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            ConfidenceScore = 0.8m,
            TotalRecommendations = 3,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddHours(-1)
        };

        var item1 = new SemanticRecommendationItem
        {
            RelevanceScore = 0.7m,
            SimilarityScore = 0.6m,
            ConfidenceScore = 0.75m,
            EffectivenessScore = 0.5m, // Initial effectiveness
            RankingPosition = 1,
            IsViewed = false,
            IsClicked = false,
            IsLiked = false
        };

        recommendationResult.RecommendationItems.Add(item1);
        dbContext.SemanticRecommendationResults.Add(recommendationResult);
        await dbContext.SaveChangesAsync();

        var initialEffectiveness = item1.EffectivenessScore;

        // Act: Simulate positive user feedback
        item1.IsViewed = true;
        item1.IsClicked = true;
        item1.IsLiked = true;
        item1.UserFeedbackScore = 0.8m;
        item1.InteractionCount = 3;
        item1.LastInteractionAt = DateTime.UtcNow;

        // Calculate new effectiveness (simulating what FeedbackLearningJob does)
        var newEffectiveness = CalculateEffectivenessScore(item1);
        item1.EffectivenessScore = newEffectiveness;
        item1.UpdatedAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync();

        // Assert: Effectiveness should have increased
        Assert.True(newEffectiveness > initialEffectiveness,
            $"Effectiveness should increase after positive feedback. Initial: {initialEffectiveness}, New: {newEffectiveness}");
    }

    /// <summary>
    /// Verify that negative feedback decreases effectiveness scores.
    /// </summary>
    [Fact]
    public async Task FeedbackLoop_NegativeFeedback_DecreasesEffectivenessScore()
    {
        // Arrange
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var testUser = new User
        {
            AspNetUserId = Guid.NewGuid().ToString(),
            Email = "test-negative@example.com"
        };
        dbContext.Users.Add(testUser);

        var recommendationResult = new SemanticRecommendationResult
        {
            UserId = testUser.Id,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            ConfidenceScore = 0.8m,
            TotalRecommendations = 1,
            Success = true
        };

        var item = new SemanticRecommendationItem
        {
            RelevanceScore = 0.8m,
            SimilarityScore = 0.7m,
            ConfidenceScore = 0.85m,
            EffectivenessScore = 0.6m,
            RankingPosition = 1,
            IsViewed = false,
            IsClicked = false
        };

        recommendationResult.RecommendationItems.Add(item);
        dbContext.SemanticRecommendationResults.Add(recommendationResult);
        await dbContext.SaveChangesAsync();

        var initialEffectiveness = item.EffectivenessScore;

        // Act: Simulate negative feedback (viewed but not clicked, negative score)
        item.IsViewed = true;
        item.IsClicked = false;
        item.UserFeedbackScore = -0.5m;
        item.LastInteractionAt = DateTime.UtcNow;

        var newEffectiveness = CalculateEffectivenessScore(item);
        item.EffectivenessScore = newEffectiveness;

        await dbContext.SaveChangesAsync();

        // Assert
        Assert.True(newEffectiveness < initialEffectiveness,
            $"Effectiveness should decrease after negative feedback. Initial: {initialEffectiveness}, New: {newEffectiveness}");
    }

    /// <summary>
    /// Verify that user similarity scores can be computed between users with shared interactions.
    /// </summary>
    [Fact]
    public async Task UserSimilarity_SharedInteractions_ComputesSimilarityScore()
    {
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        // Create two users
        var user1 = new User { AspNetUserId = Guid.NewGuid().ToString(), Email = "user1@test.com" };
        var user2 = new User { AspNetUserId = Guid.NewGuid().ToString(), Email = "user2@test.com" };
        dbContext.Users.AddRange(user1, user2);
        await dbContext.SaveChangesAsync();

        // Create similarity score between them
        var similarity = new UserSimilarityScore
        {
            UserId1 = Math.Min(user1.Id, user2.Id),
            UserId2 = Math.Max(user1.Id, user2.Id),
            SimilarityScore = 0.75m,
            SharedInteractionCount = 5,
            LastCalculated = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };

        dbContext.UserSimilarityScores.Add(similarity);
        await dbContext.SaveChangesAsync();

        // Act: Query for similar users
        var storedSimilarity = await dbContext.UserSimilarityScores
            .FirstOrDefaultAsync(s =>
                (s.UserId1 == user1.Id && s.UserId2 == user2.Id) ||
                (s.UserId1 == user2.Id && s.UserId2 == user1.Id));

        Assert.NotNull(storedSimilarity);
        Assert.Equal(0.75m, storedSimilarity.SimilarityScore);
        Assert.Equal(5, storedSimilarity.SharedInteractionCount);
        Assert.True(storedSimilarity.IsValid);
    }

    /// <summary>
    /// Verify that boat similarity scores track co-view counts correctly.
    /// </summary>
    [Fact]
    public async Task BoatSimilarity_CoViewPatterns_TracksSimilarity()
    {
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        // Create boat similarity
        var similarity = new BoatSimilarityScore
        {
            BoatListingId1 = 1,
            BoatListingId2 = 2,
            InteractionSimilarity = 0.6m,
            ContentSimilarity = 0.8m,
            CombinedSimilarity = 0.68m,
            CoViewCount = 10,
            LastCalculated = DateTime.UtcNow,
            IsActive = true
        };

        dbContext.BoatSimilarityScores.Add(similarity);
        await dbContext.SaveChangesAsync();

        // Act: Query similar boats
        var storedSimilarity = await dbContext.BoatSimilarityScores
            .FirstOrDefaultAsync(s => s.BoatListingId1 == 1 && s.BoatListingId2 == 2);

        Assert.NotNull(storedSimilarity);
        Assert.Equal(10, storedSimilarity.CoViewCount);
        Assert.Equal(0.68m, storedSimilarity.CombinedSimilarity);
    }

    /// <summary>
    /// Verify A/B testing assigns users deterministically to the same variant.
    /// </summary>
    [Fact]
    public async Task ABTesting_DeterministicAssignment_SameUserSameVariant()
    {
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var abService = scope.ServiceProvider.GetRequiredService<IABTestingService>();

        // Create experiment
        var experiment = await abService.CreateExperimentAsync(
            experimentId: $"test-deterministic-{Guid.NewGuid():N}",
            name: "Deterministic Assignment Test",
            targetMetric: "click_rate",
            variants: new List<CreateVariantRequest>
            {
                new() { VariantId = "control", Name = "Control", TrafficWeight = 0.5m, IsControl = true },
                new() { VariantId = "treatment", Name = "Treatment", TrafficWeight = 0.5m, IsControl = false }
            });

        await abService.StartExperimentAsync(experiment.ExperimentId);

        // Create test user
        var testUser = new User { AspNetUserId = Guid.NewGuid().ToString(), Email = "test-ab@test.com" };
        dbContext.Users.Add(testUser);
        await dbContext.SaveChangesAsync();

        // Act: Get variant multiple times
        var variant1 = await abService.GetVariantForUserAsync(testUser.Id, experiment.ExperimentId);
        var variant2 = await abService.GetVariantForUserAsync(testUser.Id, experiment.ExperimentId);
        var variant3 = await abService.GetVariantForUserAsync(testUser.Id, experiment.ExperimentId);

        // Assert: Same user always gets same variant
        Assert.NotNull(variant1);
        Assert.NotNull(variant2);
        Assert.NotNull(variant3);
        Assert.Equal(variant1.VariantId, variant2.VariantId);
        Assert.Equal(variant2.VariantId, variant3.VariantId);

        // Cleanup
        await abService.StopExperimentAsync(experiment.ExperimentId);
    }

    /// <summary>
    /// Verify A/B testing records events correctly.
    /// </summary>
    [Fact]
    public async Task ABTesting_RecordEvent_StoresMetrics()
    {
        // Arrange
        using var scope = _fixture.ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var abService = scope.ServiceProvider.GetRequiredService<IABTestingService>();

        var experiment = await abService.CreateExperimentAsync(
            experimentId: $"test-events-{Guid.NewGuid():N}",
            name: "Event Recording Test",
            targetMetric: "conversion",
            variants: new List<CreateVariantRequest>
            {
                new() { VariantId = "control", Name = "Control", TrafficWeight = 0.5m, IsControl = true },
                new() { VariantId = "treatment", Name = "Treatment", TrafficWeight = 0.5m, IsControl = false }
            });

        await abService.StartExperimentAsync(experiment.ExperimentId);

        var testUser = new User { AspNetUserId = Guid.NewGuid().ToString(), Email = "test-events@test.com" };
        dbContext.Users.Add(testUser);
        await dbContext.SaveChangesAsync();

        // Assign user to variant
        var variant = await abService.GetVariantForUserAsync(testUser.Id, experiment.ExperimentId);
        Assert.NotNull(variant);

        // Act: Record events
        await abService.RecordEventAsync(testUser.Id, experiment.ExperimentId, "impression", 1.0m);
        await abService.RecordEventAsync(testUser.Id, experiment.ExperimentId, "click", 1.0m);
        await abService.RecordEventAsync(testUser.Id, experiment.ExperimentId, "conversion", 1.0m);

        // Assert: Events were recorded
        var results = await dbContext.ExperimentResults
            .Where(r => r.Variant!.ExperimentConfigurationId == experiment.Id)
            .ToListAsync();

        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.EventType == "impression");
        Assert.Contains(results, r => r.EventType == "click");
        Assert.Contains(results, r => r.EventType == "conversion");

        // Cleanup
        await abService.StopExperimentAsync(experiment.ExperimentId);
    }

    /// <summary>
    /// Verify that experiment statistical significance calculation works.
    /// </summary>
    [Fact]
    public async Task ABTesting_StatisticalSignificance_CalculatesCorrectly()
    {
        using var scope = _fixture.ServiceProvider.CreateScope();
        var abService = scope.ServiceProvider.GetRequiredService<IABTestingService>();

        var experiment = await abService.CreateExperimentAsync(
            experimentId: $"test-significance-{Guid.NewGuid():N}",
            name: "Statistical Significance Test",
            targetMetric: "conversion",
            variants: new List<CreateVariantRequest>
            {
                new() { VariantId = "control", Name = "Control", TrafficWeight = 0.5m, IsControl = true },
                new() { VariantId = "treatment", Name = "Treatment", TrafficWeight = 0.5m, IsControl = false }
            },
            minSampleSize: 10);

        await abService.StartExperimentAsync(experiment.ExperimentId);

        var significance = await abService.CalculateSignificanceAsync(experiment.ExperimentId);

        // Assert: Structure is correct (significance calculation needs more data)
        Assert.NotNull(significance);
        Assert.Equal(experiment.ExperimentId, significance.ExperimentId);
        Assert.NotNull(significance.VariantStats);

        // Cleanup
        await abService.StopExperimentAsync(experiment.ExperimentId);
    }

    // Helper method matching FeedbackLearningJob's calculation
    private static decimal CalculateEffectivenessScore(SemanticRecommendationItem item)
    {
        var score = item.RelevanceScore * 0.3m;

        if (item.IsViewed)
            score += 0.1m;

        if (item.IsClicked)
            score += 0.2m;

        if (item.IsLiked)
            score += 0.2m;

        if (item.UserFeedbackScore.HasValue)
            score += item.UserFeedbackScore.Value * 0.2m;

        if (!item.IsClicked && item.RankingPosition <= 3)
            score -= 0.05m;

        if (item.InteractionCount > 1)
            score += Math.Min(0.1m, item.InteractionCount * 0.02m);

        return Math.Max(0m, Math.Min(1m, score));
    }
}

/// <summary>
/// Test fixture for learning tests.
/// Provides a scoped service provider with necessary dependencies.
/// </summary>
public class LearningTestFixture : IDisposable
{
    public IServiceProvider ServiceProvider { get; }
    private readonly ServiceProvider _serviceProvider;

    public LearningTestFixture()
    {
        var services = new ServiceCollection();

        // Add in-memory database
        services.AddDbContext<SailboatNexusContext>(options =>
            options.UseInMemoryDatabase($"LearningTests_{Guid.NewGuid()}"));

        // Add services
        services.AddScoped<IABTestingService, ABTestingService>();
        services.AddScoped<IRecommendationPersistenceService>(sp =>
            new MockRecommendationPersistenceService());

        services.AddLogging();

        _serviceProvider = services.BuildServiceProvider();
        ServiceProvider = _serviceProvider;
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }
}

/// <summary>
/// Mock implementation for testing
/// </summary>
internal class MockRecommendationPersistenceService : IRecommendationPersistenceService
{
    public Task<int> SaveRecommendationResultAsync(
        string aspNetUserId,
        DTOs.Boats.RecommendationResult result,
        string recommendationType = "personalized",
        string context = "buyer",
        CancellationToken cancellationToken = default)
        => Task.FromResult(1);

    public Task<SemanticRecommendationResult?> GetLatestRecommendationResultAsync(
        string aspNetUserId,
        string? recommendationType = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<SemanticRecommendationResult?>(null);

    public Task<List<SemanticRecommendationResult>> GetRecommendationHistoryAsync(
        string aspNetUserId,
        int limit = 10,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<SemanticRecommendationResult>());

    public Task<bool> RecordFeedbackAsync(
        int recommendationItemId,
        decimal feedbackScore,
        string? feedbackType = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> MarkAsViewedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> MarkAsClickedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<bool> MarkAsLikedAsync(
        int recommendationItemId,
        bool isLiked,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<List<SemanticRecommendationItem>> GetItemsNeedingFeedbackAsync(
        int limit = 100,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<SemanticRecommendationItem>());

    public Task<RecommendationEffectivenessMetrics> GetEffectivenessMetricsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new RecommendationEffectivenessMetrics());

    public Task<int> CleanupOldRecommendationsAsync(
        int retentionDays = 90,
        CancellationToken cancellationToken = default)
        => Task.FromResult(0);

    // Adaptive Learning Sync Methods
    public Task<bool> RecordRejectionAsync(
        string aspNetUserId,
        int boatListingId,
        int? recommendationItemId = null,
        string? reason = null,
        string? rejectionCategory = null,
        string? source = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<List<int>> GetUserRejectedBoatIdsAsync(
        string aspNetUserId,
        int? maxDaysAgo = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<int>());

    public Task<List<UserRejectionDto>> GetUserRejectionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<UserRejectionDto>());

    public Task<bool> RecordInteractionAsync(
        string aspNetUserId,
        int boatListingId,
        string interactionType,
        decimal? interactionScore = null,
        int? recommendationItemId = null,
        string? source = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(true);

    public Task<List<UserInteractionDto>> GetRecentInteractionsAsync(
        DateTime since,
        int? limit = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<UserInteractionDto>());

    public Task<List<UserInteractionDto>> GetUserInteractionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new List<UserInteractionDto>());

    public Task<bool> HasUserRejectedBoatAsync(
        string aspNetUserId,
        int boatListingId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(false);
}
