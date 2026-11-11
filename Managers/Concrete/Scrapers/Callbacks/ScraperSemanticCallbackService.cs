using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Semantic;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Semantic;
using SailNexus.Services.Semantic.Sub;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Semantic-intelligence scraper callback impl: analysis, market
/// intelligence, recommendations, learning feedback.
///
/// Carved out of the old <c>ScraperCallbackManager.Semantic</c> +
/// <c>Helpers</c> partials (T-0688 Wave E). Cluster lineage assignment +
/// PromoteToActiveAnalysis transaction ordering, the narrow
/// "non-Clustering" InvalidOperationException catch, the manual-trigger
/// detached-analysis path (RunId &lt;= 0), and every SignalR payload shape
/// are preserved byte-for-byte from the pre-split impl.
///
/// CLAUDE.md "broadcasts originate inside the stream consumer" rule:
/// this service IS the stream consumer's handler — the
/// <see cref="SailNexus.Services.Scrapers.StreamMessageDispatcher"/> calls
/// it from inside the per-message scope, so the SignalR sends here remain
/// the canonical one source of truth for these payloads.
/// </summary>
public sealed class ScraperSemanticCallbackService : IScraperSemanticCallbackService
{
    private readonly IScraperRunRepository _runRepo;
    private readonly ISemanticAnalysisRepository _semanticAnalysisRepo;
    private readonly IMarketIntelligenceRepository _marketIntelligenceRepo;
    private readonly ISemanticClusterRepository _semanticClusterRepo;
    private readonly ISemanticClusterItemRepository _semanticClusterItemRepo;
    private readonly ISemanticRecommendationRepository _semanticRecommendationRepo;
    private readonly IAdaptiveLearningRepository _adaptiveLearningRepo;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly IClusterLineageAssigner _clusterLineageAssigner;
    private readonly ISemanticBroadcaster _semanticBroadcaster;
    private readonly ILogger<ScraperSemanticCallbackService> _logger;

    public ScraperSemanticCallbackService(
        IScraperRunRepository runRepo,
        ISemanticAnalysisRepository semanticAnalysisRepo,
        IMarketIntelligenceRepository marketIntelligenceRepo,
        ISemanticClusterRepository semanticClusterRepo,
        ISemanticClusterItemRepository semanticClusterItemRepo,
        ISemanticRecommendationRepository semanticRecommendationRepo,
        IAdaptiveLearningRepository adaptiveLearningRepo,
        IHubContext<ScraperHub> hubContext,
        IClusterLineageAssigner clusterLineageAssigner,
        ISemanticBroadcaster semanticBroadcaster,
        ILogger<ScraperSemanticCallbackService> logger)
    {
        _runRepo = runRepo;
        _semanticAnalysisRepo = semanticAnalysisRepo;
        _marketIntelligenceRepo = marketIntelligenceRepo;
        _semanticClusterRepo = semanticClusterRepo;
        _semanticClusterItemRepo = semanticClusterItemRepo;
        _semanticRecommendationRepo = semanticRecommendationRepo;
        _adaptiveLearningRepo = adaptiveLearningRepo;
        _hubContext = hubContext;
        _clusterLineageAssigner = clusterLineageAssigner;
        _semanticBroadcaster = semanticBroadcaster;
        _logger = logger;
    }

    public async Task<SemanticAnalysisProcessingResult> ProcessSemanticAnalysisAsync(SemanticAnalysisCallbackRequest request)
    {
        // Manual-trigger analyses (/api/SemanticIntelligence/analyze-all-listings) arrive
        // with RunId=0 / ScraperId=0. They are not tied to a scraper run, so we treat them
        // as detached analyses and persist with nullable FKs.
        var isManualTrigger = request.RunId <= 0;
        ScraperRun? run = null;
        if (!isManualTrigger)
        {
            run = await _runRepo.GetByIdAsync(request.RunId);
            if (run == null)
            {
                _logger.LogWarning(
                    "Scraper run {RunId} not found for semantic analysis; persisting as detached manual-trigger result",
                    request.RunId);
                isManualTrigger = true;
            }
        }

        _logger.LogInformation(
            "Processing semantic analysis results for run {RunId}, scraper {ScraperId}, manual={Manual}",
            request.RunId, request.ScraperId, isManualTrigger);

        var analysisResult = new SemanticAnalysisResult
        {
            AnalysisId = request.AnalysisResults.AnalysisId ?? Guid.NewGuid().ToString(),
            ScraperRunId = isManualTrigger ? (int?)null : request.RunId,
            ScraperId = request.ScraperId > 0 ? (int?)request.ScraperId : null,
            AnalysisType = ScraperCallbackHelpers.GetAnalysisTypeFromDto(request.AnalysisResults.AnalysisType),
            Success = request.AnalysisResults.Success,
            ProcessingTimeMs = request.AnalysisResults.ProcessingTimeMs,
            InsightsSummary = request.AnalysisResults.InsightsSummary ?? string.Empty,
            ComponentsUsed = string.Join(", ", request.AnalysisResults.ComponentsUsed ?? new List<string>()),
            ConfidenceScore = request.AnalysisResults.ConfidenceScore,
            CreatedAt = DateTime.UtcNow
        };

        // AddAsync persists immediately so analysisResult.Id is populated before
        // cluster children (which carry SemanticAnalysisResultId FK) are added.
        await _semanticAnalysisRepo.AddAsync(analysisResult);

        // Extract and store clusters if present
        if (request.AnalysisResults.ClusteringResults?.Clusters?.Any() == true)
        {
            await ProcessSemanticClustersFromDtoAsync(analysisResult.Id, request.AnalysisResults.ClusteringResults.Clusters);
        }

        // Update run metadata when this analysis is tied to a real scraper run
        if (run != null)
        {
            var currentMetadata = string.IsNullOrEmpty(run.LogOutput) ? "{}" : run.LogOutput;
            var metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(currentMetadata) ?? new Dictionary<string, object>();
            metadata["semantic_analysis_id"] = analysisResult.AnalysisId;
            metadata["semantic_analysis_timestamp"] = request.Timestamp;
            metadata["analysis_type"] = request.AnalysisResults.AnalysisType;
            run.LogOutput = JsonSerializer.Serialize(metadata);

            await _runRepo.UpdateAsync(run);
        }

        // Notify via SignalR
        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisCompleted, analysisResult.AnalysisId, new
        {
            runId = request.RunId,
            scraperId = request.ScraperId,
            scraperName = run?.ScraperConfiguration?.Name ?? (isManualTrigger ? "Manual" : "Unknown"),
            analysisType = analysisResult.AnalysisType.ToString(),
            analysisId = analysisResult.AnalysisId,
            confidenceScore = analysisResult.ConfidenceScore,
            insightsSummary = analysisResult.InsightsSummary,
            success = analysisResult.Success,
            timestamp = request.Timestamp,
            pythonService = true,
            manualTrigger = isManualTrigger
        });

        _logger.LogInformation("Semantic analysis results stored successfully - Analysis ID: {AnalysisId}", analysisResult.AnalysisId);

        return new SemanticAnalysisProcessingResult
        {
            Success = true,
            Message = "Semantic analysis results processed and stored successfully",
            AnalysisId = analysisResult.AnalysisId,
            EntityId = analysisResult.Id
        };
    }

    public async Task<MarketIntelligenceProcessingResult> ProcessMarketIntelligenceAsync(MarketIntelligenceCallbackRequest request)
    {
        var run = await _runRepo.GetByIdAsync(request.RunId);
        if (run == null)
        {
            return new MarketIntelligenceProcessingResult
            {
                Success = false,
                Message = $"Scraper run {request.RunId} not found"
            };
        }

        _logger.LogInformation("Processing market intelligence results for run {RunId}, scraper {ScraperId}",
            request.RunId, request.ScraperId);

        var semanticAnalysisResult = await _semanticAnalysisRepo.GetByScraperRunAsync(request.RunId);
        var analysisResultId = semanticAnalysisResult?.FirstOrDefault()?.Id ?? 0;

        var marketOverview = request.IntelligenceResults.MarketIntelligence?.MarketOverview;
        var marketOverviewSummary = marketOverview != null
            ? $"Total: {marketOverview.TotalListings}, New: {marketOverview.NewListingsThisWeek}, Avg: {marketOverview.AveragePrice:C}, Trend: {marketOverview.TrendDirection}"
            : string.Empty;

        var marketIntelligence = new MarketIntelligenceResult
        {
            ScraperRunId = request.RunId,
            ScraperId = request.ScraperId,
            AnalysisId = request.IntelligenceResults.AnalysisId ?? Guid.NewGuid().ToString(),
            AnalysisScope = request.IntelligenceResults.AnalysisScope ?? "comprehensive",
            MarketOverview = marketOverviewSummary,
            DataPointsAnalyzed = request.IntelligenceResults.TotalItemsAnalyzed,
            ConfidenceScore = request.IntelligenceResults.ConfidenceScore,
            ProcessingTimeMs = request.IntelligenceResults.ProcessingTimeMs,
            Success = request.IntelligenceResults.Success,
            CreatedAt = DateTime.UtcNow
        };

        await _marketIntelligenceRepo.AddAsync(marketIntelligence);

        // Update run metadata
        var currentMetadata = string.IsNullOrEmpty(run.LogOutput) ? "{}" : run.LogOutput;
        var metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(currentMetadata) ?? new Dictionary<string, object>();
        metadata["market_intelligence_id"] = marketIntelligence.Id;
        metadata["market_intelligence_timestamp"] = request.Timestamp;
        run.LogOutput = JsonSerializer.Serialize(metadata);

        await _runRepo.UpdateAsync(run);

        // Notify via SignalR
        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.MarketIntelligenceGenerated, analysisResultId.ToString(), new
        {
            runId = request.RunId,
            scraperId = request.ScraperId,
            scraperName = run.ScraperConfiguration?.Name ?? "Unknown",
            marketCategory = marketIntelligence.AnalysisScope,
            confidenceScore = marketIntelligence.ConfidenceScore,
            dataPointsAnalyzed = marketIntelligence.DataPointsAnalyzed,
            insightPriority = "normal",
            intelligenceId = marketIntelligence.Id,
            success = true,
            timestamp = request.Timestamp,
            pythonService = true
        });

        _logger.LogInformation("Market intelligence results stored successfully - Intelligence ID: {IntelligenceId}", marketIntelligence.Id);

        return new MarketIntelligenceProcessingResult
        {
            Success = true,
            Message = "Market intelligence results processed and stored successfully",
            IntelligenceId = marketIntelligence.Id,
            MarketCategory = marketIntelligence.AnalysisScope
        };
    }

    public async Task<RecommendationsProcessingResult> ProcessRecommendationsAsync(RecommendationsCallbackRequest request)
    {
        var run = await _runRepo.GetByIdAsync(request.RunId);
        if (run == null)
        {
            return new RecommendationsProcessingResult
            {
                Success = false,
                Message = $"Scraper run {request.RunId} not found"
            };
        }

        _logger.LogInformation("Processing recommendation results for run {RunId}, scraper {ScraperId}",
            request.RunId, request.ScraperId);

        var recommendationsData = request.Recommendations.Recommendations;
        var recommendationResult = new SemanticRecommendationResult
        {
            ScraperRunId = request.RunId,
            ScraperId = request.ScraperId,
            AnalysisId = request.Recommendations.AnalysisId ?? Guid.NewGuid().ToString(),
            RecommendationType = ScraperCallbackHelpers.GetRecommendationTypeFromDto(recommendationsData.RecommendationType),
            RecommendationContext = recommendationsData.RecommendationContext ?? "general",
            ConfidenceScore = request.Recommendations.ConfidenceScore,
            TotalRecommendations = recommendationsData.TotalRecommendations,
            Explanation = recommendationsData.Explanation ?? string.Empty,
            ProcessingTimeMs = request.Recommendations.ProcessingTimeMs,
            Success = request.Recommendations.Success,
            CreatedAt = DateTime.UtcNow,
            PersonalizationFactorsSnapshot = recommendationsData.PersonalizationFactors is not null
                ? JsonSerializer.Serialize(recommendationsData.PersonalizationFactors)
                : null,
            MarketContextSnapshot = recommendationsData.MarketContext.HasValue
                ? recommendationsData.MarketContext.Value.GetRawText()
                : null
        };

        // Create recommendation items
        if (recommendationsData.Recommendations?.Any() == true)
        {
            foreach (var itemDto in recommendationsData.Recommendations)
            {
                var recommendationItem = new SemanticRecommendationItem
                {
                    ItemId = itemDto.ItemId ?? Guid.NewGuid().ToString(),
                    BoatDataJson = JsonSerializer.Serialize(itemDto.BoatData ?? new object()),
                    SimilarityScore = itemDto.SimilarityScore,
                    RelevanceScore = itemDto.RelevanceScore,
                    InvestmentScore = itemDto.InvestmentScore,
                    MarketAnalysisJson = itemDto.MarketAnalysis != null ? JsonSerializer.Serialize(itemDto.MarketAnalysis) : null,
                    RecommendationReasonsJson = JsonSerializer.Serialize(itemDto.RecommendationReasons?.Select(r => r.Reason).ToList() ?? new List<string>()),
                    RankingPosition = itemDto.RankingPosition,
                    CreatedAt = DateTime.UtcNow,
                    SemanticRecommendationResult = recommendationResult
                };
                recommendationResult.RecommendationItems.Add(recommendationItem);
            }
        }

        await _semanticRecommendationRepo.AddAsync(recommendationResult);

        // Update run metadata
        var currentMetadata = string.IsNullOrEmpty(run.LogOutput) ? "{}" : run.LogOutput;
        var metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(currentMetadata) ?? new Dictionary<string, object>();
        metadata["recommendation_result_id"] = recommendationResult.Id;
        metadata["recommendations_timestamp"] = request.Timestamp;
        run.LogOutput = JsonSerializer.Serialize(metadata);

        await _runRepo.UpdateAsync(run);

        // Notify via SignalR
        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.RecommendationsCompleted, new
        {
            runId = request.RunId,
            scraperId = request.ScraperId,
            scraperName = run.ScraperConfiguration?.Name ?? "Unknown",
            recommendationsCount = recommendationsData.TotalRecommendations,
            recommendationResultId = recommendationResult.Id,
            analysisId = recommendationResult.AnalysisId,
            recommendationType = recommendationResult.RecommendationType.ToString(),
            confidenceScore = recommendationResult.ConfidenceScore,
            success = true,
            timestamp = request.Timestamp,
            pythonService = true
        });

        _logger.LogInformation("Recommendation results processed successfully for run {RunId}", request.RunId);

        return new RecommendationsProcessingResult
        {
            Success = true,
            Message = "Recommendation results processed successfully"
        };
    }

    public async Task<LearningFeedbackProcessingResult> ProcessLearningFeedbackAsync(LearningFeedbackCallbackRequest request)
    {
        var run = await _runRepo.GetByIdAsync(request.RunId);
        if (run == null)
        {
            return new LearningFeedbackProcessingResult
            {
                Success = false,
                Message = $"Scraper run {request.RunId} not found"
            };
        }

        _logger.LogInformation("Processing adaptive learning results for run {RunId}, scraper {ScraperId}",
            request.RunId, request.ScraperId);

        var learningResult = new AdaptiveLearningResult
        {
            ScraperRunId = request.RunId,
            ScraperId = request.ScraperId,
            AnalysisId = request.Adaptations.LearningEventId ?? $"learning_{request.RunId}_{DateTime.UtcNow:yyyyMMddHHmmss}",
            LearningEventId = request.Adaptations.LearningEventId,
            LearningValue = request.Adaptations.Adaptations.LearningValue,
            NewRulesCreated = request.Adaptations.Adaptations.NewRulesCreated,
            AdaptationsApplied = request.Adaptations.Adaptations.AdaptationsApplied,
            PerformanceImprovement = request.Adaptations.Adaptations.PerformanceImprovement,
            PatternsDiscovered = request.Adaptations.Adaptations.PatternsDiscovered,
            ModelUpdates = request.Adaptations.Adaptations.ModelUpdates,
            LearningMode = request.Adaptations.Adaptations.LearningMode,
            ProcessingTimeMs = request.Adaptations.ProcessingTimeMs,
            Success = request.Adaptations.Success,
            RuleApplied = ScraperCallbackHelpers.GetFirstRuleName(request.Adaptations.Adaptations.ScraperAdaptations),
            ImprovementType = ScraperCallbackHelpers.GetImprovementType(request.Adaptations.Adaptations.PerformanceMetrics),
            ConfidenceScore = request.Adaptations.ConfidenceScore,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        // Create learning rules from scraper adaptations
        if (request.Adaptations.Adaptations.ScraperAdaptations?.Any() == true)
        {
            foreach (var scraperAdaptation in request.Adaptations.Adaptations.ScraperAdaptations)
            {
                if (scraperAdaptation.RulesUpdated?.Any() == true)
                {
                    foreach (var adaptationRule in scraperAdaptation.RulesUpdated)
                    {
                        var learningRule = new AdaptiveLearningRule
                        {
                            RuleId = adaptationRule.RuleId ?? Guid.NewGuid().ToString(),
                            RuleName = ScraperCallbackHelpers.GenerateRuleName(adaptationRule.RuleType ?? "general", adaptationRule.Action ?? "unknown"),
                            RuleDescription = $"{adaptationRule.Condition} -> {adaptationRule.Action}",
                            RuleType = adaptationRule.RuleType ?? "general",
                            RuleCategory = scraperAdaptation.AdaptationType,
                            ConditionsJson = adaptationRule.Condition,
                            ActionsJson = adaptationRule.Action,
                            Priority = (int)Math.Round(adaptationRule.Priority),
                            ConfidenceScore = Math.Min(1.0m, adaptationRule.SuccessRate / 100.0m),
                            ImpactScore = ScraperCallbackHelpers.CalculateImpactScore(adaptationRule.Performance, scraperAdaptation.ImprovementPercentage),
                            ApplicationCount = 0,
                            SuccessCount = 0,
                            IsActive = adaptationRule.IsNewRule || scraperAdaptation.ShouldRetain,
                            CreatedAt = DateTime.UtcNow,
                            AdaptiveLearningResult = learningResult
                        };
                        learningResult.LearningRules.Add(learningRule);
                    }
                }
            }
        }

        await _adaptiveLearningRepo.AddAsync(learningResult);

        // Update run metadata
        var currentMetadata = string.IsNullOrEmpty(run.LogOutput) ? "{}" : run.LogOutput;
        var metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(currentMetadata) ?? new Dictionary<string, object>();
        metadata["learning_result_id"] = learningResult.Id;
        metadata["adaptive_learning_timestamp"] = request.Timestamp;
        run.LogOutput = JsonSerializer.Serialize(metadata);

        await _runRepo.UpdateAsync(run);

        // Notify via SignalR
        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.AdaptiveLearningCompleted, new
        {
            runId = request.RunId,
            scraperId = request.ScraperId,
            scraperName = run.ScraperConfiguration?.Name ?? "Unknown",
            learningValue = request.Adaptations.Adaptations.LearningValue,
            adaptationsApplied = request.Adaptations.Adaptations.AdaptationsApplied,
            learningResultId = learningResult.Id,
            analysisId = learningResult.AnalysisId,
            learningEventId = learningResult.LearningEventId,
            performanceImprovement = learningResult.PerformanceImprovement,
            newRulesCreated = learningResult.NewRulesCreated,
            patternsDiscovered = learningResult.PatternsDiscovered,
            learningMode = learningResult.LearningMode,
            success = request.Adaptations.Success,
            timestamp = request.Timestamp,
            pythonService = true
        });

        _logger.LogInformation("Adaptive learning results processed successfully for run {RunId}", request.RunId);

        return new LearningFeedbackProcessingResult
        {
            Success = true,
            Message = "Adaptive learning results processed successfully"
        };
    }

    // ------------------------------------------------------------------
    // Stateful private helper — moved from the old Helpers partial.
    // Uses the cluster repos + lineage assigner + analysis repo +
    // semantic broadcaster, so it stays with the Semantic service.
    // ------------------------------------------------------------------

    private async Task ProcessSemanticClustersFromDtoAsync(int analysisResultId, List<ClusterResult> clusters, CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (var clusterDto in clusters)
            {
                // Promoted-column extraction. Falls back to legacy MetadataJson
                // values when the v1 payload only carries them in dictionaries.
                var algorithm = clusterDto.AlgorithmUsed ?? string.Empty;
                var silhouette = clusterDto.SilhouetteScore;
                var p10 = clusterDto.CentroidPriceP10;
                var p50 = clusterDto.CentroidPriceP50;
                var p90 = clusterDto.CentroidPriceP90;

                var cluster = new SemanticCluster
                {
                    SemanticAnalysisResultId = analysisResultId,
                    ClusterId = clusterDto.ClusterId ?? Guid.NewGuid().ToString(),
                    Label = clusterDto.Label ?? "Unnamed Cluster",
                    Description = ScraperCallbackHelpers.BuildClusterDescription(clusterDto),
                    Size = clusterDto.Size,
                    CoherenceScore = clusterDto.CoherenceScore,
                    CentroidFeaturesJson = JsonSerializer.Serialize(clusterDto.CentroidFeatures ?? new Dictionary<string, decimal>()),
                    RepresentativeItemsJson = JsonSerializer.Serialize(clusterDto.RepresentativeItems ?? new List<RepresentativeItem>()),
                    KeyThemes = clusterDto.KeyThemes?.Any() == true ? string.Join(", ", clusterDto.KeyThemes) : null,
                    MarketCategory = clusterDto.MarketCategory,
                    CreatedAt = DateTime.UtcNow,
                    AlgorithmUsed = algorithm,
                    SilhouetteScore = silhouette,
                    CentroidPriceP10 = p10,
                    CentroidPriceP50 = p50,
                    CentroidPriceP90 = p90,
                };

                // Legacy AveragePriceFrom/To. Prefer p10/p90 when present;
                // otherwise compute from the centroid feature dict as before.
                if (p10.HasValue && p90.HasValue)
                {
                    cluster.AveragePriceFrom = p10;
                    cluster.AveragePriceTo = p90;
                }
                else if (clusterDto.CentroidFeatures != null)
                {
                    decimal avgPrice = 0;
                    if (clusterDto.CentroidFeatures.TryGetValue("price", out avgPrice) ||
                        clusterDto.CentroidFeatures.TryGetValue("avg_price", out avgPrice) ||
                        clusterDto.CentroidFeatures.TryGetValue("average_price", out avgPrice))
                    {
                        if (avgPrice > 0)
                        {
                            cluster.AveragePriceFrom = avgPrice * 0.8m;
                            cluster.AveragePriceTo = avgPrice * 1.2m;
                        }
                    }
                }

                await _semanticClusterRepo.AddAsync(cluster);
                await _semanticClusterRepo.SaveChangesAsync(cancellationToken); // Ensure ID is generated before creating child items

                // Full cluster membership (v2 payload). For v1 payloads where
                // clusterDto.Items is empty, fall back to RepresentativeItems
                // so the legacy scraper-driven path keeps working unchanged.
                var hasFullMembership = clusterDto.Items?.Count > 0;
                if (hasFullMembership)
                {
                    foreach (var item in clusterDto.Items!)
                    {
                        int? boatListingId = ScraperCallbackHelpers.TryParseBoatListingId(item.ItemId);
                        decimal? residual = null;
                        if (cluster.CentroidPriceP50.HasValue && item.Price.HasValue && item.Price.Value > 0)
                        {
                            residual = cluster.CentroidPriceP50.Value - item.Price.Value;
                        }

                        var clusterItem = new SemanticClusterItem
                        {
                            SemanticClusterId = cluster.Id,
                            BoatListingId = boatListingId,
                            ExternalItemId = item.ItemId,
                            ItemTitle = item.Title ?? "Unknown Item",
                            SimilarityScore = item.SimilarityScore,
                            IsRepresentative = item.IsRepresentative,
                            PriceResidual = residual,
                            ItemType = item.IsRepresentative ? "representative" : "member",
                            CreatedAt = DateTime.UtcNow,
                            AddedDate = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow,
                        };
                        await _semanticClusterItemRepo.AddAsync(clusterItem);
                    }
                }
                else if (clusterDto.RepresentativeItems?.Any() == true)
                {
                    foreach (var item in clusterDto.RepresentativeItems)
                    {
                        var clusterItem = new SemanticClusterItem
                        {
                            SemanticClusterId = cluster.Id,
                            BoatListingId = ScraperCallbackHelpers.TryParseBoatListingId(item.ItemId),
                            ExternalItemId = item.ItemId,
                            ItemTitle = item.Title ?? "Unknown Item",
                            SimilarityScore = item.SimilarityScore,
                            IsRepresentative = true,
                            ItemContentJson = JsonSerializer.Serialize(item.Properties ?? new Dictionary<string, string>()),
                            ItemType = "representative",
                            CreatedAt = DateTime.UtcNow,
                            AddedDate = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow,
                        };
                        await _semanticClusterItemRepo.AddAsync(clusterItem);
                    }
                }
            }

            await _semanticClusterItemRepo.SaveChangesAsync(cancellationToken);

            // Lineage assignment runs BEFORE promotion so it can see the
            // still-current "previous active" analysis as the parent reference
            // when computing Jaccard overlap with the freshly-stored clusters.
            try
            {
                await _clusterLineageAssigner.AssignLineageAsync(analysisResultId, cancellationToken);
            }
            catch (Exception lineageEx)
            {
                _logger.LogWarning(lineageEx,
                    "Cluster lineage assignment failed for analysis {AnalysisId}; clusters will have empty ClusterKey.",
                    analysisResultId);
            }

            // Active-analysis pointer flip: makes the freshly-stored clusters
            // the ones backing the Market Map. Wrapped in a transaction inside
            // the repository so the filtered unique index never sees two
            // active clustering rows at once.
            //
            // Catch is INTENTIONALLY narrow: only the "non-Clustering" intent
            // exception swallows. Everything else (DB transactions, concurrent
            // access, retry-strategy violations) propagates so it isn't silently
            // mislabeled — that bug cost a recluster every run in dev.
            try
            {
                await _semanticAnalysisRepo.PromoteToActiveAnalysisAsync(analysisResultId, cancellationToken);
            }
            catch (InvalidOperationException promoteEx) when (promoteEx.Message.Contains("not Clustering", StringComparison.Ordinal))
            {
                _logger.LogWarning(promoteEx, "Skipped active-analysis promotion for {AnalysisId} (non-Clustering analysis type).", analysisResultId);
            }

            _logger.LogInformation("Stored {Count} semantic clusters for analysis {AnalysisId}", clusters.Count, analysisResultId);

            // Slice 7: tell the cluster admin UI the recluster finished.
            // Best-effort — broadcast failure can't unwind the persisted
            // analysis. Look up the friendly AnalysisId string + aggregate
            // silhouette so the toast on the frontend is meaningful.
            try
            {
                var summary = await _semanticAnalysisRepo.GetByIdAsync(analysisResultId);
                var silhouetteValues = clusters
                    .Where(c => c.SilhouetteScore.HasValue)
                    .Select(c => c.SilhouetteScore!.Value)
                    .ToList();
                decimal? avgSilhouette = silhouetteValues.Count > 0
                    ? silhouetteValues.Average()
                    : null;
                await _semanticBroadcaster.BroadcastClusteringFinishedAsync(
                    summary?.AnalysisId ?? analysisResultId.ToString(),
                    clusterCount: clusters.Count,
                    averageSilhouette: avgSilhouette,
                    durationMs: 0,
                    cancellationToken);
            }
            catch (Exception broadcastEx)
            {
                _logger.LogWarning(broadcastEx,
                    "ClusteringFinished broadcast failed for analysis {AnalysisId}", analysisResultId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process semantic clusters from DTO for analysis result {AnalysisResultId}", analysisResultId);
            throw; // Don't swallow exceptions - let caller handle
        }
    }
}
