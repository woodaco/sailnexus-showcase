using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for FeedbackLearningJob
/// </summary>
public class FeedbackLearningJobTests : TestBase
{
    // T-0688: split ISemanticRecommendationClient — FeedbackLearningJob only
    // calls TrackUserInteractionAsync, which now lives on ISemanticUserActivityClient.
    private readonly Mock<ISemanticUserActivityClient> _mockSemanticClient;
    private readonly Mock<IRecommendationPersistenceService> _mockPersistenceService;
    private readonly Mock<IServiceDiscoveryService> _mockServiceDiscovery;
    private readonly Mock<SailNexus.Services.AdaptiveLearning.ILearningRulePublisher> _mockLearningRulePublisher;
    private readonly Mock<ILogger<FeedbackLearningJob>> _mockLogger;
    private readonly FeedbackLearningJob _sut;

    public FeedbackLearningJobTests()
    {
        _mockSemanticClient = new Mock<ISemanticUserActivityClient>();
        _mockPersistenceService = new Mock<IRecommendationPersistenceService>();
        _mockServiceDiscovery = new Mock<IServiceDiscoveryService>();
        _mockLearningRulePublisher = new Mock<SailNexus.Services.AdaptiveLearning.ILearningRulePublisher>();
        _mockLogger = CreateMockLogger<FeedbackLearningJob>();

        // Service discovery returns ready by default so existing tests pass through the guard
        _mockServiceDiscovery
            .Setup(x => x.WaitForServiceReadyAsync(It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _sut = new FeedbackLearningJob(
            DbContext,
            _mockSemanticClient.Object,
            _mockPersistenceService.Object,
            _mockServiceDiscovery.Object,
            _mockLearningRulePublisher.Object,
            _mockLogger.Object
        );
    }

    #region ProcessPendingFeedbackAsync Tests

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithNoPendingFeedback_ShouldReturnEarly()
    {
        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem>());

        await _sut.ProcessPendingFeedbackAsync();

        _mockPersistenceService.Verify(
            x => x.GetItemsNeedingFeedbackAsync(100, It.IsAny<CancellationToken>()),
            Times.Once);
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithPendingFeedback_ShouldProcessItems()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = true,
            IsViewed = true,
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 2,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_click",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithLikedItem_ShouldSendLikeInteraction()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = false,
            IsViewed = true,
            IsLiked = true,  // Liked item
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_like",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithPositiveFeedbackScore_ShouldSendPositiveFeedback()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = true,
            IsViewed = true,
            UserFeedbackScore = 0.8m,  // Positive feedback
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_positive_feedback",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithNegativeFeedbackScore_ShouldSendNegativeFeedback()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = true,
            IsViewed = true,
            UserFeedbackScore = -0.5m,  // Negative feedback
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_negative_feedback",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithNeutralFeedbackScore_ShouldSendNeutralFeedback()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = true,
            IsViewed = true,
            UserFeedbackScore = 0m,  // Neutral feedback
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_neutral_feedback",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithViewOnlyItem_ShouldSendViewInteraction()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = false,
            IsViewed = true,  // View only
            IsLiked = false,
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            LastInteractionAt = DateTime.UtcNow
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_view",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithNoInteractions_ShouldSendImpressionInteraction()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            RecommendationContext = "buyer",
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = recommendationResult.Id,
            SemanticRecommendationResult = recommendationResult,
            BoatListingId = 1,
            ItemId = "boat-1",
            IsClicked = false,
            IsViewed = false,  // No interactions
            IsLiked = false,
            RelevanceScore = 0.85m,
            ConfidenceScore = 0.9m,
            SimilarityScore = 0.8m,
            EffectivenessScore = 0.75m,
            RankingPosition = 1,
            InteractionCount = 0,
            CreatedAt = DateTime.UtcNow.AddHours(-1)
        };
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                user.AspNetUserId,
                "recommendation_impression",
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WhenSemanticClientThrows_ShouldContinueWithOtherItems()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser(1, "user@test.com");
        await DbContext.Users.AddAsync(user);

        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            User = user,
            RecommendationType = RecommendationType.Personalized,
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem1 = CreateFeedbackItem(1, recommendationResult.Id, true);
        var feedbackItem2 = CreateFeedbackItem(2, recommendationResult.Id, true);

        recommendationResult.RecommendationItems.Add(feedbackItem1);
        recommendationResult.RecommendationItems.Add(feedbackItem2);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem1, feedbackItem2 });

        var callCount = 0;
        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 1)
                    throw new Exception("Service failure");
                return Task.FromResult(true);
            });

        // Act
        await _sut.ProcessPendingFeedbackAsync();

        // Assert - should have attempted both items
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WithNoUserInResult_ShouldSkipItem()
    {
        var recommendationResult = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = null,  // No user
            User = null,
            RecommendationType = RecommendationType.Personalized,
            Success = true,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.SemanticRecommendationResults.AddAsync(recommendationResult);

        var feedbackItem = CreateFeedbackItem(1, recommendationResult.Id, true);
        recommendationResult.RecommendationItems.Add(feedbackItem);
        await DbContext.SaveChangesAsync();

        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem> { feedbackItem });

        await _sut.ProcessPendingFeedbackAsync();

        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_WhenPersistenceServiceThrows_ShouldPropagateException()
    {
        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var exception = await Assert.ThrowsAsync<Exception>(() => _sut.ProcessPendingFeedbackAsync());
        Assert.Equal("Database error", exception.Message);
    }

    [Fact]
    public async Task ProcessPendingFeedbackAsync_ShouldLogCompletionMetrics()
    {
        _mockPersistenceService
            .Setup(x => x.GetItemsNeedingFeedbackAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SemanticRecommendationItem>());

        await _sut.ProcessPendingFeedbackAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Starting feedback learning job");
    }

    #endregion

    #region UpdateEffectivenessScoresAsync Tests

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithNoRecentResults_ShouldReturnEarly()
    {
        // Arrange - empty database

        await _sut.UpdateEffectivenessScoresAsync();

        // Assert - no exception thrown, method completes successfully
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No recent recommendation results");
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithRecentResults_ShouldUpdateScores()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            IsViewed = true,
            RelevanceScore = 0.8m,
            EffectivenessScore = 0.5m, // Original score
            RankingPosition = 1,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        await _sut.UpdateEffectivenessScoresAsync();

        var updatedItem = await DbContext.SemanticRecommendationItems.FindAsync(1);
        Assert.NotNull(updatedItem);
        // Effectiveness score should be recalculated based on interactions
        // With IsClicked=true, IsViewed=true, RelevanceScore=0.8, RankingPosition=1
        // Expected: 0.8 * 0.3 + 0.1 (viewed) + 0.2 (clicked) = 0.54
        Assert.NotEqual(0.5m, updatedItem.EffectivenessScore);
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithOldResults_ShouldNotProcess()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10), // Older than 7 days
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);
        await DbContext.SaveChangesAsync();

        await _sut.UpdateEffectivenessScoresAsync();

        // Assert - should log no recent results
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No recent recommendation results");
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithUnsuccessfulResult_ShouldNotProcess()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = false,  // Not successful
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);
        await DbContext.SaveChangesAsync();

        await _sut.UpdateEffectivenessScoresAsync();

        // Assert - should log no recent results because Success filter excludes it
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No recent recommendation results");
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithNoSignificantChange_ShouldNotUpdate()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        // Set effectiveness score to what the calculation would produce
        // For IsClicked=true, IsViewed=true, RelevanceScore=0.5, RankingPosition=5:
        // 0.5 * 0.3 + 0.1 + 0.2 = 0.45
        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            IsViewed = true,
            RelevanceScore = 0.5m,
            EffectivenessScore = 0.45m, // Already calculated value
            RankingPosition = 5,  // Not top 3
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        await _sut.UpdateEffectivenessScoresAsync();

        // Assert - should log no scores required updating
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No effectiveness scores required updating");
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WithMultipleItems_ShouldUpdateAllEligible()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item1 = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            IsViewed = true,
            IsLiked = true,
            RelevanceScore = 0.9m,
            EffectivenessScore = 0.1m,  // Very different from calculated
            RankingPosition = 1,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };

        var item2 = new SemanticRecommendationItem
        {
            Id = 2,
            SemanticRecommendationResultId = result.Id,
            IsClicked = false,
            IsViewed = true,
            RelevanceScore = 0.6m,
            EffectivenessScore = 0.1m,  // Very different from calculated
            RankingPosition = 2,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };

        result.RecommendationItems.Add(item1);
        result.RecommendationItems.Add(item2);
        await DbContext.SaveChangesAsync();

        // Act
        await _sut.UpdateEffectivenessScoresAsync();

        // Assert
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Updated");
    }

    [Fact]
    public async Task UpdateEffectivenessScoresAsync_WhenDbThrows_ShouldPropagateException()
    {
        // Arrange - using a mock that throws for this specific test
        var mockDbContext = new Mock<SailboatNexusContext>(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"TestDb_{Guid.NewGuid()}")
            .Options);

        mockDbContext.Setup(x => x.SemanticRecommendationResults)
            .Throws(new Exception("Database connection failed"));

        var job = new FeedbackLearningJob(
            mockDbContext.Object,
            _mockSemanticClient.Object,
            _mockPersistenceService.Object,
            _mockServiceDiscovery.Object,
            _mockLearningRulePublisher.Object,
            _mockLogger.Object
        );

        await Assert.ThrowsAsync<Exception>(() => job.UpdateEffectivenessScoresAsync());
    }

    #endregion

    #region AnalyzeFeedbackPatternsAsync Tests

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_WithNoFeedbackData_ShouldCompleteSuccessfully()
    {
        // Arrange - empty database

        await _sut.AnalyzeFeedbackPatternsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed feedback pattern analysis for 0 recommendation types");
    }

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_WithFeedbackData_ShouldLogPatterns()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            UserFeedbackScore = 0.8m,
            RelevanceScore = 0.9m,
            EffectivenessScore = 0.85m,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.AnalyzeFeedbackPatternsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed feedback pattern analysis");
    }

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_WhenSemanticClientFails_ShouldContinueWithoutThrowing()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            UserFeedbackScore = 0.5m,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Python service unavailable"));

        await _sut.AnalyzeFeedbackPatternsAsync();

        // Assert - should complete without throwing
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "Failed to send pattern data to Python");
    }

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_WithOldData_ShouldNotProcess()
    {
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-35),  // Older than 30 days
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            UserFeedbackScore = 0.8m,
            CreatedAt = DateTime.UtcNow.AddDays(-35)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        await _sut.AnalyzeFeedbackPatternsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed feedback pattern analysis for 0 recommendation types");
    }

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_WithMultipleRecommendationTypes_ShouldLogAll()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        // Create results with different recommendation types
        var result1 = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
            RecommendationType = RecommendationType.Personalized
        };
        var result2 = new SemanticRecommendationResult
        {
            Id = 2,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
            RecommendationType = RecommendationType.Similar
        };
        await DbContext.SemanticRecommendationResults.AddRangeAsync(result1, result2);

        var item1 = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result1.Id,
            IsClicked = true,
            UserFeedbackScore = 0.8m,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        };
        var item2 = new SemanticRecommendationItem
        {
            Id = 2,
            SemanticRecommendationResultId = result2.Id,
            IsClicked = true,
            UserFeedbackScore = 0.6m,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        };
        result1.RecommendationItems.Add(item1);
        result2.RecommendationItems.Add(item2);
        await DbContext.SaveChangesAsync();

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.AnalyzeFeedbackPatternsAsync();

        // Assert
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed feedback pattern analysis for 2 recommendation types");
    }

    [Fact]
    public async Task AnalyzeFeedbackPatternsAsync_ShouldSendPatternDataToPython()
    {
        // Arrange
        var user = TestFixtures.CreateTestUser();
        await DbContext.Users.AddAsync(user);

        var result = new SemanticRecommendationResult
        {
            Id = 1,
            UserId = user.Id,
            Success = true,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
            RecommendationType = RecommendationType.Personalized
        };
        await DbContext.SemanticRecommendationResults.AddAsync(result);

        var item = new SemanticRecommendationItem
        {
            Id = 1,
            SemanticRecommendationResultId = result.Id,
            IsClicked = true,
            UserFeedbackScore = 0.8m,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        };
        result.RecommendationItems.Add(item);
        await DbContext.SaveChangesAsync();

        _mockSemanticClient
            .Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.AnalyzeFeedbackPatternsAsync();

        // Assert
        _mockSemanticClient.Verify(
            x => x.TrackUserInteractionAsync(
                "system",
                "feedback_pattern_analysis",
                It.Is<Dictionary<string, object>>(d => d.ContainsKey("recommendation_type")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion

    #region CleanupOldFeedbackDataAsync Tests

    [Fact]
    public async Task CleanupOldFeedbackDataAsync_ShouldCallPersistenceServiceCleanup()
    {
        _mockPersistenceService
            .Setup(x => x.CleanupOldRecommendationsAsync(90, It.IsAny<CancellationToken>()))
            .ReturnsAsync(15);

        await _sut.CleanupOldFeedbackDataAsync();

        _mockPersistenceService.Verify(
            x => x.CleanupOldRecommendationsAsync(90, It.IsAny<CancellationToken>()),
            Times.Once);
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Cleaned up 15 old recommendation records");
    }

    [Fact]
    public async Task CleanupOldFeedbackDataAsync_WhenPersistenceServiceThrows_ShouldPropagateException()
    {
        _mockPersistenceService
            .Setup(x => x.CleanupOldRecommendationsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Cleanup failed"));

        await Assert.ThrowsAsync<Exception>(() => _sut.CleanupOldFeedbackDataAsync());
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Failed to cleanup old feedback data");
    }

    [Fact]
    public async Task CleanupOldFeedbackDataAsync_WhenNoRecordsToClean_ShouldLogZeroCount()
    {
        _mockPersistenceService
            .Setup(x => x.CleanupOldRecommendationsAsync(90, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        await _sut.CleanupOldFeedbackDataAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Cleaned up 0 old recommendation records");
    }

    [Fact]
    public async Task CleanupOldFeedbackDataAsync_ShouldUse90DayRetention()
    {
        _mockPersistenceService
            .Setup(x => x.CleanupOldRecommendationsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        await _sut.CleanupOldFeedbackDataAsync();

        // Assert - verify the exact retention days parameter
        _mockPersistenceService.Verify(
            x => x.CleanupOldRecommendationsAsync(90, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion

    #region Helper Methods

    private SemanticRecommendationItem CreateFeedbackItem(int id, int resultId, bool isClicked)
    {
        return new SemanticRecommendationItem
        {
            Id = id,
            SemanticRecommendationResultId = resultId,
            BoatListingId = id,
            ItemId = $"boat-{id}",
            IsClicked = isClicked,
            IsViewed = true,
            RelevanceScore = 0.8m,
            ConfidenceScore = 0.85m,
            SimilarityScore = 0.75m,
            EffectivenessScore = 0.7m,
            RankingPosition = id,
            InteractionCount = 1,
            CreatedAt = DateTime.UtcNow.AddHours(-2),
            LastInteractionAt = DateTime.UtcNow.AddHours(-1)
        };
    }

    #endregion
}
