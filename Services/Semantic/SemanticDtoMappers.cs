using SailNexus.DTOs.Configuration;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;
using System.Text.Json;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Shared pure-DTO mappers extracted from the legacy partial-class
/// SemanticIntelligenceService.Mappers / Statistics / CleanupAndBulk
/// files when T-0688 split the god-class into 14 narrow services.
/// These have no logger/context/external-service dependencies, so they
/// remain static helpers shared across the narrow impls.
/// </summary>
internal static class SemanticDtoMappers
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static JsonSerializerOptions JsonOptions => JsonOpts;

    public static SemanticAnalysisResultDto MapToAnalysisResultDto(SemanticAnalysisResult result)
    {
        return new SemanticAnalysisResultDto
        {
            Id = result.Id,
            ScraperRunId = result.ScraperRunId,
            ScraperId = result.ScraperId,
            AnalysisId = result.AnalysisId,
            AnalysisType = result.AnalysisType.ToString(),
            ConfidenceScore = result.ConfidenceScore,
            ProcessingTimeMs = result.ProcessingTimeMs,
            ComponentsUsed = result.ComponentsUsed.Split(',', StringSplitOptions.RemoveEmptyEntries),
            InsightsSummary = result.InsightsSummary,
            Success = result.Success,
            ErrorMessage = result.ErrorMessage,
            CreatedAt = result.CreatedAt,
            Metadata = new List<AnalysisMetadataDto>()
        };
    }

    public static SemanticClusterDto MapToClusterDto(SemanticCluster cluster)
    {
        var centroidFeatures = new CentroidFeaturesDto
        {
            AveragePrice = (cluster.AveragePriceFrom + cluster.AveragePriceTo) / 2,
            DominantLocation = cluster.MarketCategory,
            QualityScore = cluster.CoherenceScore,
            CommonFeatures = cluster.KeyThemes?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() ?? new()
        };

        return new SemanticClusterDto
        {
            Id = cluster.Id,
            ClusterId = cluster.ClusterId,
            Label = cluster.Label,
            Description = cluster.Description,
            Size = cluster.Size,
            CoherenceScore = cluster.CoherenceScore,
            KeyThemes = cluster.KeyThemes?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>(),
            MarketCategory = cluster.MarketCategory,
            AveragePriceFrom = cluster.AveragePriceFrom,
            AveragePriceTo = cluster.AveragePriceTo,
            CreatedAt = cluster.CreatedAt,
            RepresentativeItems = cluster.Items?.Where(i => i.IsRepresentative).Select(MapToClusterItemDto).ToList() ?? new(),
            CentroidFeatures = centroidFeatures
        };
    }

    public static SemanticClusterItemDto MapToClusterItemDto(SemanticClusterItem item)
    {
        var itemContent = new ClusterItemContentDto
        {
            Title = item.ItemTitle,
            SourceUrl = item.ItemUrl,
            Make = item.BoatListing?.Make,
            Model = item.BoatListing?.Model,
            Year = item.BoatListing?.Year,
            Price = item.BoatListing?.Price,
            Length = item.BoatListing?.LengthOverall,
            City = item.BoatListing?.City,
            State = item.BoatListing?.State,
            BoatType = item.BoatListing?.BoatType,
            HullMaterial = item.BoatListing?.HullMaterial,
            EngineHours = item.BoatListing?.EngineHours,
            FuelType = item.BoatListing?.EngineType,
            Condition = item.BoatListing?.Condition,
            Description = item.BoatListing?.Description,
            ListingDate = item.BoatListing?.FirstSeenDate
        };

        return new SemanticClusterItemDto
        {
            Id = item.Id,
            BoatListingId = item.BoatListingId,
            ExternalItemId = item.ExternalItemId,
            ItemTitle = item.ItemTitle,
            ItemUrl = item.ItemUrl,
            SimilarityScore = item.SimilarityScore,
            DistanceFromCentroid = item.DistanceFromCentroid,
            IsRepresentative = item.IsRepresentative,
            CreatedAt = item.CreatedAt,
            ItemContent = itemContent,
            BoatListing = item.BoatListing != null ? new BoatListingSummaryDto
            {
                Id = item.BoatListing.Id,
                Title = item.BoatListing.Title,
                Make = item.BoatListing.Make ?? string.Empty,
                Model = item.BoatListing.Model ?? string.Empty,
                Year = item.BoatListing.Year ?? 0,
                Price = item.BoatListing.Price,
                LengthOverall = item.BoatListing.LengthOverall ?? 0m,
                MainImageUrl = item.BoatListing.MainImageUrl,
                City = item.BoatListing.City,
                State = item.BoatListing.State,
                SourceUrl = item.BoatListing.SourceUrl
            } : null
        };
    }

    public static MarketIntelligenceResultDto MapToMarketIntelligenceDto(MarketIntelligenceResult result)
    {
        return new MarketIntelligenceResultDto
        {
            Id = result.Id,
            ScraperRunId = result.ScraperRunId,
            ScraperId = result.ScraperId,
            AnalysisId = result.AnalysisId,
            AnalysisScope = result.AnalysisScope,
            MarketOverview = result.MarketOverview,
            ConfidenceScore = result.ConfidenceScore,
            ProcessingTimeMs = result.ProcessingTimeMs,
            DataPointsAnalyzed = result.DataPointsAnalyzed,
            Success = result.Success,
            ErrorMessage = result.ErrorMessage,
            CreatedAt = result.CreatedAt,
            MarketSegments = result.MarketSegments?.Select(MapToMarketSegmentDto).ToList() ?? new()
        };
    }

    public static MarketSegmentDto MapToMarketSegmentDto(MarketSegmentResult segment)
    {
        var characteristics = new List<string>();
        var opportunities = new List<string>();
        var risks = new List<string>();
        var recommendations = new List<string>();

        try
        {
            if (!string.IsNullOrWhiteSpace(segment.CharacteristicsJson))
                characteristics = JsonSerializer.Deserialize<List<string>>(segment.CharacteristicsJson) ?? new();
            if (!string.IsNullOrWhiteSpace(segment.OpportunitiesJson))
                opportunities = JsonSerializer.Deserialize<List<string>>(segment.OpportunitiesJson) ?? new();
            if (!string.IsNullOrWhiteSpace(segment.RisksJson))
                risks = JsonSerializer.Deserialize<List<string>>(segment.RisksJson) ?? new();
            if (!string.IsNullOrWhiteSpace(segment.RecommendationsJson))
                recommendations = JsonSerializer.Deserialize<List<string>>(segment.RecommendationsJson) ?? new();
        }
        catch
        {
            // Ignore JSON deserialization errors
        }

        return new MarketSegmentDto
        {
            Id = segment.Id,
            SegmentName = segment.SegmentName,
            SegmentType = segment.SegmentType,
            Description = segment.Description,
            MarketSize = segment.MarketSize,
            MarketSharePercentage = segment.MarketSharePercentage,
            AveragePrice = segment.AveragePrice,
            PriceRangeMin = segment.PriceRangeMin,
            PriceRangeMax = segment.PriceRangeMax,
            GrowthRate = segment.GrowthRate,
            DemandLevel = segment.DemandLevel,
            SupplyLevel = segment.SupplyLevel,
            CompetitiveIntensity = segment.CompetitiveIntensity,
            KeyCharacteristics = characteristics,
            Opportunities = opportunities,
            Risks = risks,
            Recommendations = recommendations,
            CreatedAt = segment.CreatedAt
        };
    }

    public static AdaptiveLearningRuleDto MapToLearningRuleDto(AdaptiveLearningRule rule, ILogger? logger = null)
    {
        var conditions = new List<RuleConditionDto>();
        if (!string.IsNullOrWhiteSpace(rule.ConditionsJson))
        {
            try
            {
                var conditionsData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(rule.ConditionsJson) ?? new();
                conditions = conditionsData.Select(c => new RuleConditionDto
                {
                    ConditionType = c.GetValueOrDefault("condition_type", "")?.ToString() ?? string.Empty,
                    Field = c.GetValueOrDefault("field", "")?.ToString() ?? string.Empty,
                    Operator = c.GetValueOrDefault("operator", "")?.ToString() ?? string.Empty,
                    Value = c.GetValueOrDefault("value", ""),
                    LogicalOperator = c.GetValueOrDefault("logical_operator", "")?.ToString()
                }).ToList();
            }
            catch (JsonException ex)
            {
                logger?.LogDebug(ex, "Failed to deserialize rule conditions JSON, using empty default");
            }
        }

        var actions = new List<RuleActionDto>();
        if (!string.IsNullOrWhiteSpace(rule.ActionsJson))
        {
            try
            {
                var actionsData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(rule.ActionsJson) ?? new();
                actions = actionsData.Select(a => new RuleActionDto
                {
                    ActionType = a.GetValueOrDefault("action_type", "")?.ToString() ?? string.Empty,
                    Target = a.GetValueOrDefault("target", "")?.ToString() ?? string.Empty,
                    Description = a.GetValueOrDefault("description", "")?.ToString(),
                    Parameters = new RuleActionParametersDto
                    {
                        Method = a.GetValueOrDefault("method", "")?.ToString() ?? "",
                        TargetValue = a.GetValueOrDefault("target_value", "")?.ToString(),
                        ModificationType = a.GetValueOrDefault("modification_type", "")?.ToString() ?? "",
                        Value = a.GetValueOrDefault("value"),
                        ExecutionOrder = Convert.ToInt32(a.GetValueOrDefault("execution_order", 0))
                    }
                }).ToList();
            }
            catch (JsonException ex)
            {
                logger?.LogDebug(ex, "Failed to deserialize rule actions JSON, using empty default");
            }
        }

        return new AdaptiveLearningRuleDto
        {
            Id = rule.Id,
            RuleId = rule.RuleId,
            RuleName = rule.RuleName,
            RuleDescription = rule.RuleDescription,
            RuleType = rule.RuleType,
            RuleCategory = rule.RuleCategory,
            Priority = rule.Priority,
            ConfidenceScore = rule.ConfidenceScore,
            ImpactScore = rule.ImpactScore,
            ApplicationCount = rule.ApplicationCount,
            SuccessCount = rule.SuccessCount,
            SuccessRate = rule.SuccessRate,
            IsActive = rule.IsActive,
            CreatedAt = rule.CreatedAt,
            LastAppliedAt = rule.LastAppliedAt,
            ExpiresAt = rule.ExpiresAt,
            Conditions = conditions,
            Actions = actions
        };
    }

    public static AdaptiveLearningRuleDto MapToLearningRuleDtoCompact(AdaptiveLearningRule rule)
    {
        return new AdaptiveLearningRuleDto
        {
            Id = rule.Id,
            RuleId = rule.RuleId,
            RuleName = rule.RuleName,
            RuleDescription = rule.RuleDescription,
            RuleType = rule.RuleType,
            RuleCategory = rule.RuleCategory,
            Priority = rule.Priority,
            ConfidenceScore = rule.ConfidenceScore,
            ImpactScore = rule.ImpactScore,
            ApplicationCount = rule.ApplicationCount,
            SuccessCount = rule.SuccessCount,
            SuccessRate = rule.SuccessRate,
            IsActive = rule.IsActive,
            CreatedAt = rule.CreatedAt,
            LastAppliedAt = rule.LastAppliedAt,
            ExpiresAt = rule.ExpiresAt
        };
    }

    public static AdaptiveLearningResultDto MapToLearningResultDto(AdaptiveLearningResult result, ILogger? logger = null)
    {
        var sessionData = new LearningSessionDataDto();
        var outcomes = new LearningOutcomesDto
        {
            SuccessRate = result.PerformanceImprovement,
            PerformanceImprovement = result.PerformanceImprovement,
            PatternsDiscovered = result.PatternsDiscovered,
            RulesCreated = result.NewRulesCreated,
            RulesUpdated = result.AdaptationsApplied
        };
        var performanceMetrics = new PerformanceMetricsData();
        performanceMetrics.PostLearningMetrics["processing_time_ms"] = result.ProcessingTimeMs;
        performanceMetrics.PostLearningMetrics["accuracy_score"] = result.ConfidenceScore;
        performanceMetrics.PostLearningMetrics["success_rate"] = result.Success ? 1.0m : 0.0m;
        performanceMetrics.PostLearningMetrics["patterns_discovered"] = result.PatternsDiscovered;
        performanceMetrics.PostLearningMetrics["performance_improvement"] = result.PerformanceImprovement;
        performanceMetrics.ImprovementDeltas["performance_improvement"] = result.PerformanceImprovement;
        performanceMetrics.ImprovementDeltas["learning_value"] = result.LearningValue;

        return new AdaptiveLearningResultDto
        {
            Id = result.Id,
            ScraperRunId = result.ScraperRunId ?? 0,
            ScraperId = result.ScraperId,
            AnalysisId = result.AnalysisId,
            LearningEventId = result.LearningEventId,
            LearningValue = result.LearningValue,
            NewRulesCreated = result.NewRulesCreated,
            AdaptationsApplied = result.AdaptationsApplied,
            PerformanceImprovement = result.PerformanceImprovement,
            PatternsDiscovered = result.PatternsDiscovered,
            ModelUpdates = result.ModelUpdates,
            LearningMode = result.LearningMode,
            ProcessingTimeMs = result.ProcessingTimeMs,
            Success = result.Success,
            ErrorMessage = result.ErrorMessage,
            CreatedAt = result.CreatedAt,
            ExpiresAt = result.ExpiresAt,
            IsActive = result.IsActive,
            ConfidenceScore = result.ConfidenceScore,
            RuleApplied = result.RuleApplied,
            ImprovementType = result.ImprovementType,
            UpdatedAt = result.UpdatedAt,
            SessionData = sessionData,
            Outcomes = outcomes,
            PerformanceMetrics = performanceMetrics,
            Recommendations = new List<LearningRecommendationDto>(),
            Adaptations = new List<LearningAdaptationDto>(),
            LearningRules = result.LearningRules?.Select(r => MapToLearningRuleDto(r, logger)).ToList() ?? new()
        };
    }

    public static SemanticRecommendationItemDto MapToSemanticRecommendationItemDto(SemanticRecommendationItem item)
    {
        var boatData = new RecommendationBoatDataDto();
        if (!string.IsNullOrEmpty(item.BoatDataJson))
        {
            try
            {
                boatData = JsonSerializer.Deserialize<RecommendationBoatDataDto>(item.BoatDataJson) ?? new RecommendationBoatDataDto();
            }
            catch
            {
                boatData = new RecommendationBoatDataDto();
            }
        }

        RecommendationMarketAnalysisDto? marketAnalysis = null;
        if (!string.IsNullOrEmpty(item.MarketAnalysisJson))
        {
            try
            {
                marketAnalysis = JsonSerializer.Deserialize<RecommendationMarketAnalysisDto>(item.MarketAnalysisJson);
            }
            catch
            {
                marketAnalysis = null;
            }
        }

        var reasons = new List<RecommendationReasonDto>();
        if (!string.IsNullOrEmpty(item.RecommendationReasonsJson))
        {
            try
            {
                reasons = JsonSerializer.Deserialize<List<RecommendationReasonDto>>(item.RecommendationReasonsJson) ?? new List<RecommendationReasonDto>();
            }
            catch
            {
                reasons = new List<RecommendationReasonDto>();
            }
        }

        return new SemanticRecommendationItemDto
        {
            Id = item.Id,
            BoatListingId = item.BoatListingId,
            ItemId = item.ItemId,
            SimilarityScore = item.SimilarityScore,
            RelevanceScore = item.RelevanceScore,
            InvestmentScore = item.InvestmentScore,
            RankingPosition = item.RankingPosition,
            IsViewed = item.IsViewed,
            IsClicked = item.IsClicked,
            IsLiked = item.IsLiked,
            UserFeedbackScore = item.UserFeedbackScore,
            CreatedAt = item.CreatedAt,
            LastInteractionAt = item.LastInteractionAt,
            BoatData = boatData,
            MarketAnalysis = marketAnalysis,
            RecommendationReasons = reasons
        };
    }

    public static PatternRecognitionResultDto MapToPatternRecognitionResultDto(PatternRecognitionResult pattern)
    {
        var examples = new List<PatternExampleDto>();
        if (!string.IsNullOrEmpty(pattern.ExamplesJson))
        {
            try
            {
                var examplesList = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(pattern.ExamplesJson);
                examples = examplesList?.Select(e => new PatternExampleDto
                {
                    ExampleType = e.GetValueOrDefault("type", "").ToString() ?? "",
                    Description = e.GetValueOrDefault("description", "").ToString() ?? "",
                    Data = e.GetValueOrDefault("data", "").ToString() ?? "",
                    Relevance = Convert.ToDecimal(e.GetValueOrDefault("relevance", 0)),
                    Source = e.GetValueOrDefault("source", "").ToString() ?? "",
                    Timestamp = e.ContainsKey("timestamp") ? Convert.ToDateTime(e["timestamp"]) : null
                }).ToList() ?? new List<PatternExampleDto>();
            }
            catch
            {
                examples = new List<PatternExampleDto>();
            }
        }

        var evidence = new List<PatternEvidenceDto>();
        if (!string.IsNullOrEmpty(pattern.SupportingEvidenceJson))
        {
            try
            {
                var evidenceList = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(pattern.SupportingEvidenceJson);
                evidence = evidenceList?.Select(e => new PatternEvidenceDto
                {
                    EvidenceType = e.GetValueOrDefault("type", "").ToString() ?? "",
                    Evidence = e.GetValueOrDefault("evidence", "").ToString() ?? "",
                    Strength = Convert.ToDecimal(e.GetValueOrDefault("strength", 0)),
                    Source = e.GetValueOrDefault("source", "")?.ToString(),
                    Properties = e.GetValueOrDefault("properties", new Dictionary<string, object>()) as Dictionary<string, object> ?? new()
                }).ToList() ?? new List<PatternEvidenceDto>();
            }
            catch
            {
                evidence = new List<PatternEvidenceDto>();
            }
        }

        var featureImportance = new Dictionary<string, decimal>();
        if (!string.IsNullOrEmpty(pattern.FeatureImportanceJson))
        {
            try
            {
                featureImportance = JsonSerializer.Deserialize<Dictionary<string, decimal>>(pattern.FeatureImportanceJson) ?? new();
            }
            catch
            {
                featureImportance = new Dictionary<string, decimal>();
            }
        }

        var recommendations = new List<PatternRecommendationDto>();
        if (!string.IsNullOrEmpty(pattern.ImplementationRecommendationsJson))
        {
            try
            {
                var recList = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(pattern.ImplementationRecommendationsJson);
                recommendations = recList?.Select(r => new PatternRecommendationDto
                {
                    RecommendationType = r.GetValueOrDefault("type", "").ToString() ?? "",
                    Title = r.GetValueOrDefault("title", "").ToString() ?? "",
                    Description = r.GetValueOrDefault("description", "").ToString() ?? "",
                    Priority = r.GetValueOrDefault("priority", "").ToString() ?? "",
                    Confidence = Convert.ToDecimal(r.GetValueOrDefault("confidence", 0)),
                    ExpectedImpact = r.GetValueOrDefault("expected_impact", "")?.ToString(),
                    ImplementationSteps = (r.GetValueOrDefault("steps", new List<string>()) as List<string>) ?? new(),
                    Parameters = r.GetValueOrDefault("parameters", new Dictionary<string, object>()) as Dictionary<string, object> ?? new()
                }).ToList() ?? new List<PatternRecommendationDto>();
            }
            catch
            {
                recommendations = new List<PatternRecommendationDto>();
            }
        }

        return new PatternRecognitionResultDto
        {
            Id = pattern.Id,
            SemanticAnalysisResultId = pattern.SemanticAnalysisResultId,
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
            DiscoveredAt = pattern.DiscoveredAt,
            LastObservedAt = pattern.LastObservedAt,
            IsActive = pattern.IsActive,
            ExpiresAt = pattern.ExpiresAt,
            Examples = examples,
            SupportingEvidence = evidence,
            FeatureImportance = featureImportance,
            ImplementationRecommendations = recommendations
        };
    }

    public static AdaptiveLearningConfigurationDto MapToAdaptiveLearningConfigurationDto(SailNexus.Models.Configuration.AdaptiveLearningConfiguration config)
    {
        return new AdaptiveLearningConfigurationDto
        {
            AdaptationStrategy = config.AdaptationStrategy,
            LearningRate = config.LearningRate,
            ConfidenceThreshold = config.ConfidenceThreshold,
            MaxRulesPerScraper = config.MaxRulesPerScraper,
            OptimizationFrequency = config.OptimizationFrequency,
            PerformanceThreshold = config.PerformanceThreshold,
            AutoOptimization = config.AutoOptimization,
            FeedbackIncorporation = config.FeedbackIncorporation,
            ExperimentalFeatures = config.ExperimentalFeatures,
            RuleCacheTtlMinutes = config.RuleCacheTtlMinutes,
            OptimizerWindowDays = config.OptimizerWindowDays,
            OrphanRuleArchiveDays = config.OrphanRuleArchiveDays,
            DismissalTtlDays = config.DismissalTtlDays,
            MinApplicationsBeforeDeactivation = config.MinApplicationsBeforeDeactivation,
            UpdatedAt = config.UpdatedAt,
            UpdatedBy = config.UpdatedBy
        };
    }
}
