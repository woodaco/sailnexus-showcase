using SailNexus.Jobs;
using SailNexus.Models.SemanticIntelligence;
using Xunit;

namespace SailNexus.Tests.Unit.AdaptiveLearning;

/// <summary>
/// Verifies FeedbackLearningJob.CalculateEffectivenessScore honors the
/// AdaptiveLearningConfiguration-driven weights. Regression-catches the
/// situation where the column existed but the scorer kept using
/// hardcoded constants — exactly the gap that was open before Phase 6.
/// </summary>
public class EffectivenessWeightsTests
{
    [Fact]
    public void Defaults_match_legacy_constants_so_behavior_is_identical_when_unconfigured()
    {
        var item = new SemanticRecommendationItem
        {
            RelevanceScore = 0.8m,
            IsClicked = true,
            IsViewed = true,
            IsLiked = false,
            UserFeedbackScore = null,
            RankingPosition = 5,
            InteractionCount = 1,
        };

        var defaults = EffectivenessWeights.Defaults;
        // 0.3 * 0.8 + 0.1 + 0.2 = 0.54
        var score = FeedbackLearningJob.CalculateEffectivenessScore(item, defaults);
        Assert.Equal(0.54m, score);
    }

    [Fact]
    public void Custom_weights_shift_the_score()
    {
        var item = new SemanticRecommendationItem
        {
            RelevanceScore = 1.0m,
            IsClicked = true,
            RankingPosition = 5,
            InteractionCount = 1,
        };

        var weights = new EffectivenessWeights
        {
            Relevance = 0m,    // ignore relevance entirely
            Clicked = 1.0m,    // a click alone is full effectiveness
        };

        var score = FeedbackLearningJob.CalculateEffectivenessScore(item, weights);
        Assert.Equal(1.0m, score);
    }

    [Fact]
    public void PositionPenalty_applies_when_top_3_not_clicked()
    {
        var item = new SemanticRecommendationItem
        {
            RelevanceScore = 0.5m,
            IsClicked = false,
            RankingPosition = 2,
            InteractionCount = 1,
        };

        var weights = new EffectivenessWeights
        {
            Relevance = 1.0m,
            PositionPenalty = 0.3m,
        };

        // 0.5 - 0.3 = 0.2
        var score = FeedbackLearningJob.CalculateEffectivenessScore(item, weights);
        Assert.Equal(0.2m, score);
    }

    [Fact]
    public void Score_is_clamped_to_unit_range()
    {
        var item = new SemanticRecommendationItem
        {
            RelevanceScore = 1.0m,
            IsClicked = true,
            IsViewed = true,
            IsLiked = true,
            UserFeedbackScore = 1.0m,
            InteractionCount = 100,
        };

        // Maxed-out weights that would overshoot 1.0.
        var weights = new EffectivenessWeights
        {
            Relevance = 1.0m,
            Viewed = 1.0m,
            Clicked = 1.0m,
            Liked = 1.0m,
            Feedback = 1.0m,
            EngagementPerInteraction = 1.0m,
            EngagementBonusCap = 1.0m,
        };

        var score = FeedbackLearningJob.CalculateEffectivenessScore(item, weights);
        Assert.InRange(score, 0m, 1m);
    }
}
