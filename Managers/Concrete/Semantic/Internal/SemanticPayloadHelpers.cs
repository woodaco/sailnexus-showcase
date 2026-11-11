using SailNexus.DTOs.Semantic;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Managers.Concrete.Semantic.Internal;

/// <summary>
/// Payload-shaping helpers for the Python /api/v1/semantic/* surface.
/// Extracted verbatim from SemanticIntelligenceManager.AnalysisHelpers.cs.
/// Pure static helpers — no DI, no state.
/// </summary>
internal static class SemanticPayloadHelpers
{
    public static string GetAnalysisEndpoint(string analysisType)
    {
        return analysisType.ToLower() switch
        {
            "clustering" => "/api/v1/semantic/cluster-content",
            "market-analysis" => "/api/v1/semantic/analyze-market",
            "recommendations" => "/api/v1/semantic/generate-recommendations",
            "adaptive-learning" => "/api/v1/semantic/adaptive-learning",
            "intelligent-decision" => "/api/v1/semantic/intelligent-decision",
            "comprehensive-analysis" => "/api/v1/semantic/comprehensive-analysis",
            _ => "/api/v1/semantic/cluster-content"
        };
    }

    // Boat metadata keys whose values must travel as JSON numbers (not strings)
    // so the Python numeric extractor (utils/data_utils.extract_numeric_from_dict)
    // accepts them. Matches the field set the working cluster-boats path sends.
    private static readonly HashSet<string> NumericMetaKeys =
        new(StringComparer.OrdinalIgnoreCase) { "price", "asking_price", "length", "loa", "year", "length_overall" };

    /// <summary>
    /// Flattens typed <see cref="ContentItemData"/> into the flat, lowercase
    /// dict shape the Python /api/v1/semantic consumers read. The typed DTO
    /// serialises top-level keys as PascalCase and nests boat fields under
    /// <c>Metadata</c>, but the Python clustering preflight reads lowercase
    /// TOP-LEVEL keys (price/length/make/...) — so the typed payload made every
    /// row drop ("clustering of 0 items -&gt; 0 clusters") even with embeddings
    /// present. Numeric fields are parsed to numbers to match cluster-boats.
    /// </summary>
    private static List<Dictionary<string, object>> FlattenContentItems(IEnumerable<ContentItemData>? items)
    {
        var result = new List<Dictionary<string, object>>();
        if (items is null) return result;
        foreach (var it in items)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = it.Id ?? string.Empty,
                ["title"] = it.Title ?? string.Empty,
                ["content"] = it.Content ?? string.Empty,
                ["url"] = it.Url ?? string.Empty,
            };
            if (it.Metadata is not null)
            {
                foreach (var kv in it.Metadata)
                {
                    var key = kv.Key.ToLowerInvariant();
                    if (NumericMetaKeys.Contains(key) && double.TryParse(kv.Value, out var num))
                        d[key] = num;
                    else
                        d[key] = kv.Value ?? string.Empty;
                }
            }
            result.Add(d);
        }
        return result;
    }

    /// <summary>
    /// Emits the clustering config as a flat snake_case dict so the .NET-chosen
    /// min/max/threshold actually reach the Python clustering engine. The typed
    /// ClusteringConfiguration serialises PascalCase, which Python ignored —
    /// silently falling back to its own defaults.
    /// </summary>
    private static Dictionary<string, object> BuildClusteringConfig(ClusteringConfiguration? cfg)
    {
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["algorithm"] = cfg?.Algorithm ?? "hybrid",
            ["min_cluster_size"] = cfg?.MinClusterSize ?? 3,
            ["max_clusters"] = cfg?.MaxClusters ?? 50,
            ["similarity_threshold"] = cfg?.SimilarityThreshold ?? 0.65m,
            ["include_insights"] = cfg?.IncludeInsights ?? true,
        };
    }

    public static object CreateAnalysisPayload(string analysisType, TriggerSemanticAnalysisRequest request)
    {
        switch (analysisType.ToLower())
        {
            case "clustering":
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    content_items = FlattenContentItems(request.Parameters.ContentItems),
                    config = BuildClusteringConfig(request.Parameters.ClusteringConfig)
                };

            case "market-analysis":
                var marketConfig = request.Parameters.MarketConfig;
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    market_data = FlattenContentItems(request.Parameters.ContentItems),
                    analysis_scope = marketConfig?.AnalysisScope ?? "comprehensive",
                    target_segments = marketConfig?.TargetSegments ?? new List<string>()
                };

            case "recommendations":
                var recConfig = request.Parameters.RecommendationConfig;
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    user_preferences = recConfig?.UserPreferences ?? new UserPreferencesData(),
                    recommendation_type = recConfig?.RecommendationType ?? "personalized",
                    context = recConfig?.Context ?? "buyer",
                    max_recommendations = recConfig?.MaxRecommendations ?? 10,
                    content_items = FlattenContentItems(request.Parameters.ContentItems)
                };

            case "adaptive-learning":
                var learningConfig = request.Parameters.LearningConfig;
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    learning_mode = learningConfig?.LearningMode ?? "hybrid",
                    learning_rate = learningConfig?.LearningRate ?? 0.1m,
                    confidence_threshold = learningConfig?.ConfidenceThreshold ?? 0.8m,
                    auto_optimization = learningConfig?.AutoOptimization ?? true
                };

            case "comprehensive-analysis":
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    content_items = FlattenContentItems(request.Parameters.ContentItems),
                    clustering_config = request.Parameters.ClusteringConfig,
                    market_config = request.Parameters.MarketConfig,
                    recommendation_config = request.Parameters.RecommendationConfig,
                    learning_config = request.Parameters.LearningConfig,
                    analysis_types = request.Parameters.AnalysisTypes,
                    context_data = request.Parameters.ContextData
                };

            default:
                return new
                {
                    run_id = request.ScraperRunId ?? 0,
                    scraper_id = request.ScraperId,
                    content_items = FlattenContentItems(request.Parameters.ContentItems)
                };
        }
    }

    public static SemanticAnalysisType ParseAnalysisTypeFromId(string? analysisId)
    {
        if (string.IsNullOrWhiteSpace(analysisId)) return SemanticAnalysisType.Clustering;

        if (analysisId.StartsWith("cluster_")) return SemanticAnalysisType.Clustering;
        if (analysisId.StartsWith("market_")) return SemanticAnalysisType.MarketIntelligence;
        if (analysisId.StartsWith("recommendations_")) return SemanticAnalysisType.Recommendations;
        if (analysisId.StartsWith("learning_")) return SemanticAnalysisType.AdaptiveLearning;
        if (analysisId.StartsWith("decision_")) return SemanticAnalysisType.IntelligentDecision;

        return SemanticAnalysisType.Clustering;
    }
}
