using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic.Internal;

/// <summary>
/// Internal callback-side fan-out: dispatches a freshly-stored analysis
/// result into its dependent persistence services (clusters, patterns,
/// market intelligence, recommendation items, learning rules). Lives only
/// inside the Semantic manager family; callers go through
/// <c>ISemanticCallbacksManager</c>.
/// </summary>
public interface ISemanticResultPersistence
{
    Task ProcessSpecificAnalysisResultsAsync(SemanticAnalysisResult analysisResult, AnalysisResults analysisResults);
    Task ProcessRecommendationItemsAsync(int recommendationResultId, RecommendationsData recommendations);
    Task ProcessLearningRulesAsync(int learningResultId, AdaptationsData adaptations);
}

public sealed class SemanticResultPersistence : ISemanticResultPersistence
{
    private readonly IClusterPersistenceService _clusters;
    private readonly IPatternRecognitionService _patterns;
    private readonly IMarketIntelligenceResultService _marketIntelligence;
    private readonly IRecommendationItemService _recommendationItems;
    private readonly IAdaptiveLearningRuleService _learningRules;
    private readonly ILogger<SemanticResultPersistence> _logger;

    public SemanticResultPersistence(
        IClusterPersistenceService clusters,
        IPatternRecognitionService patterns,
        IMarketIntelligenceResultService marketIntelligence,
        IRecommendationItemService recommendationItems,
        IAdaptiveLearningRuleService learningRules,
        ILogger<SemanticResultPersistence> logger)
    {
        _clusters = clusters;
        _patterns = patterns;
        _marketIntelligence = marketIntelligence;
        _recommendationItems = recommendationItems;
        _learningRules = learningRules;
        _logger = logger;
    }

    public async Task ProcessSpecificAnalysisResultsAsync(SemanticAnalysisResult analysisResult, AnalysisResults analysisResults)
    {
        try
        {
            if (analysisResults.ClusteringResults?.Clusters?.Any() == true)
            {
                foreach (var cluster in analysisResults.ClusteringResults.Clusters)
                {
                    var semanticCluster = new SemanticCluster
                    {
                        SemanticAnalysisResultId = analysisResult.Id,
                        ClusterId = cluster.ClusterId,
                        Label = cluster.Label,
                        Description = "Auto-generated cluster from semantic analysis",
                        Size = cluster.Size,
                        CoherenceScore = cluster.CoherenceScore,
                        CentroidFeaturesJson = JsonSerializer.Serialize(cluster.CentroidFeatures ?? new Dictionary<string, decimal>()),
                        RepresentativeItemsJson = JsonSerializer.Serialize(cluster.RepresentativeItems ?? new List<RepresentativeItem>()),
                        KeyThemes = string.Join(", ", cluster.KeyThemes ?? new List<string>()),
                        MarketCategory = cluster.MarketCategory,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _clusters.CreateClusterAsync(semanticCluster);
                    _logger.LogDebug("Created semantic cluster {ClusterLabel} with {ItemCount} items", cluster.Label, cluster.Size);
                }
            }

            if (analysisResults.PatternRecognitionResults?.Patterns?.Any() == true)
            {
                foreach (var pattern in analysisResults.PatternRecognitionResults.Patterns)
                {
                    var patternResult = new PatternRecognitionResult
                    {
                        SemanticAnalysisResultId = analysisResult.Id,
                        PatternId = pattern.PatternId,
                        PatternName = pattern.PatternName,
                        PatternDescription = pattern.PatternDescription,
                        PatternType = pattern.PatternType,
                        PatternCategory = pattern.PatternCategory,
                        ConfidenceScore = pattern.ConfidenceScore,
                        Frequency = pattern.Frequency,
                        PatternStrength = pattern.PatternStrength,
                        BusinessImpactScore = pattern.BusinessImpactScore,
                        SuccessRate = pattern.SuccessRate,
                        ExamplesJson = JsonSerializer.Serialize(pattern.Examples ?? new List<PatternExampleDto>()),
                        SupportingEvidenceJson = JsonSerializer.Serialize(pattern.SupportingEvidence ?? new List<PatternEvidenceDto>()),
                        FeatureImportanceJson = JsonSerializer.Serialize(pattern.FeatureImportance ?? new Dictionary<string, decimal>()),
                        ImplementationRecommendationsJson = JsonSerializer.Serialize(pattern.ImplementationRecommendations ?? new List<PatternRecommendationDto>()),
                        DiscoveredAt = DateTime.UtcNow,
                        IsActive = pattern.IsActive
                    };

                    await _patterns.CreatePatternRecognitionResultAsync(patternResult);
                    _logger.LogDebug("Created pattern recognition result {PatternName} with confidence {ConfidenceScore}",
                        pattern.PatternName, pattern.ConfidenceScore);
                }
            }

            if (analysisResults.MarketIntelligenceResults?.BusinessInsights?.Any() == true)
            {
                foreach (var insight in analysisResults.MarketIntelligenceResults.BusinessInsights)
                {
                    var marketResult = new MarketIntelligenceResult
                    {
                        ScraperRunId = analysisResult.ScraperRunId ?? 0,
                        ScraperId = analysisResult.ScraperId ?? 0,
                        AnalysisId = analysisResult.AnalysisId,
                        AnalysisScope = "BusinessInsight",
                        MarketOverview = $"{insight.Category}: {insight.Insight}",
                        ConfidenceScore = insight.Confidence,
                        DataPointsAnalyzed = insight.ActionItems.Count,
                        Success = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _marketIntelligence.CreateMarketIntelligenceResultAsync(marketResult);
                    _logger.LogDebug("Created market insight {Category} with confidence {Confidence}", insight.Category, insight.Confidence);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing specific analysis results for analysis {AnalysisId}", analysisResult.Id);
        }
    }

    public async Task ProcessRecommendationItemsAsync(int recommendationResultId, RecommendationsData recommendations)
    {
        try
        {
            if (recommendations.Recommendations?.Any() == true)
            {
                foreach (var item in recommendations.Recommendations)
                {
                    var boatDataDto = new RecommendationBoatDataDto
                    {
                        Title = item.BoatData.Title ?? "Recommended Boat",
                        Make = item.BoatData.Make ?? "",
                        Model = item.BoatData.Model ?? "",
                        Year = item.BoatData.Year,
                        Price = item.BoatData.Price,
                        Length = item.BoatData.LengthOverall,
                        City = item.BoatData.City ?? "",
                        State = item.BoatData.State ?? "",
                        Country = item.BoatData.Country ?? "",
                        BoatType = item.BoatData.BoatType ?? "",
                        Condition = item.BoatData.Condition ?? ""
                    };

                    var marketAnalysisDto = new RecommendationMarketAnalysisDto
                    {
                        MarketPosition = item.MarketAnalysis.MarketPosition ?? "",
                        PriceCompetitiveness = item.MarketAnalysis.PriceCompetitiveness
                    };

                    var reasonsDto = item.RecommendationReasons.Select(r => new RecommendationReasonDto
                    {
                        ReasonType = r.ReasonType ?? "",
                        Reason = r.Reason ?? "",
                        Weight = r.Weight
                    }).ToList();

                    var recommendationItem = new SemanticRecommendationItem
                    {
                        SemanticRecommendationResultId = recommendationResultId,
                        ItemId = item.ItemId,
                        BoatListingId = item.BoatListingId,
                        SimilarityScore = item.SimilarityScore,
                        RelevanceScore = item.RelevanceScore,
                        InvestmentScore = item.InvestmentScore,
                        RankingPosition = item.RankingPosition,
                        BoatDataJson = JsonSerializer.Serialize(boatDataDto),
                        MarketAnalysisJson = JsonSerializer.Serialize(marketAnalysisDto),
                        RecommendationReasonsJson = JsonSerializer.Serialize(reasonsDto),
                        CreatedAt = DateTime.UtcNow
                    };

                    await _recommendationItems.CreateSemanticRecommendationItemAsync(recommendationItem);
                    _logger.LogDebug("Created recommendation item {ItemId} with similarity score {SimilarityScore}", item.ItemId, item.SimilarityScore);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing recommendation items for recommendation result {RecommendationResultId}", recommendationResultId);
        }
    }

    public async Task ProcessLearningRulesAsync(int learningResultId, AdaptationsData adaptations)
    {
        try
        {
            if (adaptations.ScraperAdaptations?.Any() == true)
            {
                foreach (var adaptation in adaptations.ScraperAdaptations)
                {
                    if (adaptation.RulesUpdated?.Any() == true)
                    {
                        foreach (var rule in adaptation.RulesUpdated)
                        {
                            var learningRule = new AdaptiveLearningRule
                            {
                                AdaptiveLearningResultId = learningResultId,
                                RuleType = rule.RuleType ?? "ScraperAdaptation",
                                RuleName = rule.RuleId ?? $"{adaptation.AdaptationType}_Rule",
                                RuleDescription = adaptation.Description ?? "",
                                ConditionsJson = JsonSerializer.Serialize(new { condition = rule.Condition }),
                                ActionsJson = JsonSerializer.Serialize(new { action = rule.Action }),
                                Priority = (int)rule.Priority,
                                ConfidenceScore = adaptation.Confidence,
                                IsActive = true,
                                ApplicationCount = 0,
                                CreatedAt = DateTime.UtcNow
                            };

                            await _learningRules.CreateAdaptiveLearningRuleAsync(learningRule);
                            _logger.LogDebug("Created scraper learning rule {RuleName} for adaptation {AdaptationType}", rule.RuleId, adaptation.AdaptationType);
                        }
                    }
                }
            }

            if (adaptations.UserAdaptations?.Any() == true)
            {
                foreach (var userAdaptation in adaptations.UserAdaptations)
                {
                    var learningRule = new AdaptiveLearningRule
                    {
                        AdaptiveLearningResultId = learningResultId,
                        RuleType = "UserAdaptation",
                        RuleName = $"User_{userAdaptation.BehaviorPattern}",
                        RuleDescription = userAdaptation.AdaptationApplied ?? "",
                        ConditionsJson = JsonSerializer.Serialize(new { behaviorPattern = userAdaptation.BehaviorPattern, triggers = userAdaptation.LearningTriggers }),
                        ActionsJson = JsonSerializer.Serialize(new { previousWeights = userAdaptation.PreviousWeights, updatedWeights = userAdaptation.UpdatedWeights }),
                        Priority = 50,
                        ConfidenceScore = userAdaptation.Confidence,
                        IsActive = true,
                        ApplicationCount = 0,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _learningRules.CreateAdaptiveLearningRuleAsync(learningRule);
                    _logger.LogDebug("Created user learning rule for behavior pattern {BehaviorPattern}", userAdaptation.BehaviorPattern);
                }
            }

            if (adaptations.MarketAdaptations?.Any() == true)
            {
                foreach (var marketAdaptation in adaptations.MarketAdaptations)
                {
                    var marketRule = new AdaptiveLearningRule
                    {
                        AdaptiveLearningResultId = learningResultId,
                        RuleType = "MarketAdaptation",
                        RuleName = $"Market_{marketAdaptation.MarketSegment}_{marketAdaptation.AdaptationType}",
                        RuleDescription = marketAdaptation.PatternDiscovered ?? "",
                        ConditionsJson = JsonSerializer.Serialize(new { marketSegment = marketAdaptation.MarketSegment, patternDiscovered = marketAdaptation.PatternDiscovered }),
                        ActionsJson = JsonSerializer.Serialize(new { strategy = marketAdaptation.Strategy, modelUpdates = marketAdaptation.ModelUpdates }),
                        Priority = 60,
                        ConfidenceScore = marketAdaptation.Confidence,
                        IsActive = true,
                        ApplicationCount = 0,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _learningRules.CreateAdaptiveLearningRuleAsync(marketRule);
                    _logger.LogDebug("Created market learning rule for segment {MarketSegment} with adaptation {AdaptationType}", marketAdaptation.MarketSegment, marketAdaptation.AdaptationType);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing learning rules for learning result {LearningResultId}", learningResultId);
        }
    }
}
