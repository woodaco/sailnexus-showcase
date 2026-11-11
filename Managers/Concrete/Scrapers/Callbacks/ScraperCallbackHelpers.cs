using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Stateless helpers shared by the narrow scraper-callback service
/// implementations (status / semantic / cancellation / query / fixture).
///
/// Extracted from the old <c>ScraperCallbackManager.Helpers</c> partial
/// (T-0688 Wave E) as an internal static utility class — the Wave A-D
/// convention for cross-impl stateless code that doesn't justify its own
/// interface. Stateful helpers stayed inside their owning concrete impl.
/// </summary>
internal static class ScraperCallbackHelpers
{
    public static int? TryParseBoatListingId(string? externalId)
    {
        if (string.IsNullOrWhiteSpace(externalId)) return null;
        return int.TryParse(externalId, out var id) && id > 0 ? id : null;
    }

    public static string BuildClusterDescription(ClusterResult clusterDto)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(clusterDto.MarketCategory))
            parts.Add(clusterDto.MarketCategory);

        if (clusterDto.KeyThemes?.Any() == true)
            parts.Add($"Themes: {string.Join(", ", clusterDto.KeyThemes.Take(3))}");

        return parts.Any() ? string.Join(" - ", parts) : "Cluster";
    }

    public static int GetIntFromObject(object value)
    {
        return value switch
        {
            int intValue => intValue,
            JsonElement jsonElement when jsonElement.ValueKind == JsonValueKind.Number => jsonElement.GetInt32(),
            string stringValue when int.TryParse(stringValue, out var parsed) => parsed,
            _ => 0
        };
    }

    public static long GetLongFromObject(object value)
    {
        return value switch
        {
            long longValue => longValue,
            int intValue => intValue,
            JsonElement jsonElement when jsonElement.ValueKind == JsonValueKind.Number => jsonElement.GetInt64(),
            string stringValue when long.TryParse(stringValue, out var parsed) => parsed,
            _ => 0L
        };
    }

    public static string GetDefaultPhaseDisplayName(string phase)
    {
        return phase?.ToLowerInvariant() switch
        {
            "initialization" => "Initializing",
            "discovery" => "Discovering URLs",
            "navigation" => "Navigating",
            "extraction" => "Extracting Data",
            "processing" => "Processing",
            "persistence" => "Saving Results",
            "completion" => "Complete",
            "error" => "Error",
            _ => phase ?? "Processing"
        };
    }

    public static SemanticAnalysisType GetAnalysisTypeFromDto(string? analysisType)
    {
        var typeStr = analysisType?.ToLower();
        return typeStr switch
        {
            "clustering" => SemanticAnalysisType.Clustering,
            "market_intelligence" => SemanticAnalysisType.MarketIntelligence,
            "recommendations" => SemanticAnalysisType.Recommendations,
            "adaptive_learning" => SemanticAnalysisType.AdaptiveLearning,
            "intelligent_decision" => SemanticAnalysisType.Comprehensive,
            "comprehensive" => SemanticAnalysisType.Comprehensive,
            _ => SemanticAnalysisType.Clustering
        };
    }

    public static RecommendationType GetRecommendationTypeFromDto(string? recommendationType)
    {
        var typeStr = recommendationType?.ToLower();
        return typeStr switch
        {
            "personalized" => RecommendationType.Personalized,
            "similar" => RecommendationType.Similar,
            "trending" => RecommendationType.Trending,
            "best_value" => RecommendationType.BestValue,
            "investment" => RecommendationType.Investment,
            "seasonal" => RecommendationType.Seasonal,
            "market_based" => RecommendationType.MarketBased,
            _ => RecommendationType.Personalized
        };
    }

    public static string? GetFirstRuleName(List<ScraperAdaptation>? scraperAdaptations)
    {
        return scraperAdaptations?.FirstOrDefault()?.RulesUpdated?.FirstOrDefault()?.RuleId;
    }

    public static string GenerateRuleName(string ruleType, string action)
    {
        var cleanRuleType = string.IsNullOrEmpty(ruleType) ? "General" :
            char.ToUpper(ruleType[0]) + ruleType.Substring(1).ToLower();

        var cleanAction = string.IsNullOrEmpty(action) ? "Rule" :
            action.Length > 30 ? action.Substring(0, 30) + "..." : action;

        return $"{cleanRuleType}: {cleanAction}";
    }

    public static decimal CalculateImpactScore(RulePerformanceMetrics? performance, decimal improvementPercentage)
    {
        if (performance == null) return Math.Min(1.0m, improvementPercentage / 100.0m);
        return Math.Min(1.0m, Math.Abs(improvementPercentage) / 100.0m);
    }

    public static string GetImprovementType(PerformanceMetricsData? performanceMetrics)
    {
        if (performanceMetrics?.ImprovementDeltas?.Any() != true) return "general";

        var maxImprovement = performanceMetrics.ImprovementDeltas.MaxBy(kvp => kvp.Value);

        return maxImprovement.Key.ToLower() switch
        {
            "accuracy" or "precision" or "recall" => "accuracy",
            "speed" or "throughput" or "response_time" => "performance",
            "coverage" or "completeness" => "coverage",
            "error_rate" or "errors" => "error_handling",
            "quality" or "data_quality" => "quality",
            _ => "general"
        };
    }
}
