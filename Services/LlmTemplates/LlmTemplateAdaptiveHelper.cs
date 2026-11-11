using System.Text.Json;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Helpers for the adaptive (failure-driven) template-refinement path.
/// Previously private partial methods on the LlmTemplateGenerationService
/// god-class (Adaptive partial). All callers live in
/// <see cref="ILlmTemplateAdaptiveService"/>'s implementation.
/// </summary>
internal static class LlmTemplateAdaptiveHelper
{
    public static Dictionary<string, object> AnalyzeFailurePatterns(List<ScrapingFailureReport> failures)
    {
        var analysis = new Dictionary<string, object>();

        if (failures == null || !failures.Any())
            return analysis;

        var errorTypes = failures
            .GroupBy(f => f.ErrorType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        analysis["ErrorTypes"] = errorTypes;
        analysis["TotalFailures"] = failures.Count;
        analysis["MostCommonError"] = errorTypes.FirstOrDefault()?.Type ?? "Unknown";

        // Analyze field-specific failures
        var fieldFailures = failures
            .Where(f => !string.IsNullOrEmpty(f.FieldName))
            .GroupBy(f => f.FieldName)
            .Select(g => new { Field = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        analysis["FieldFailures"] = fieldFailures;
        analysis["MostProblematicField"] = fieldFailures.FirstOrDefault()?.Field ?? "Unknown";

        return analysis;
    }

    public static List<string> IdentifyCommonIssues(List<ScrapingFailureReport> failures)
    {
        var issues = new List<string>();

        if (failures == null || !failures.Any())
            return issues;

        var errorCounts = failures.GroupBy(f => f.ErrorType).ToDictionary(g => g.Key, g => g.Count());
        var threshold = failures.Count * 0.2; // Issues affecting 20% or more of failures

        foreach (var error in errorCounts.Where(e => e.Value >= threshold))
        {
            issues.Add(error.Key);
        }

        if (failures.Any(f => f.ErrorMessage?.Contains("timeout", StringComparison.OrdinalIgnoreCase) == true))
            issues.Add("timeout_issues");

        if (failures.Any(f => f.ErrorMessage?.Contains("selector", StringComparison.OrdinalIgnoreCase) == true))
            issues.Add("selector_reliability");

        if (failures.Any(f => f.ErrorMessage?.Contains("javascript", StringComparison.OrdinalIgnoreCase) == true))
            issues.Add("javascript_dependency");

        return issues;
    }

    public static Task<GeneratedScraperTemplate?> ApplyAdaptiveImprovements(ILogger logger, LlmGeneratedTemplate template, string suggestions, List<string> commonIssues)
    {
        GeneratedScraperTemplate? originalTemplate;
        try
        {
            originalTemplate = JsonSerializer.Deserialize<GeneratedScraperTemplate>(template.GeneratedTemplateJson);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to parse original template JSON for adaptive improvements");
            return Task.FromResult<GeneratedScraperTemplate?>(null);
        }

        if (originalTemplate == null)
        {
            return Task.FromResult<GeneratedScraperTemplate?>(null);
        }

        // Apply improvements based on LLM suggestions and common issues
        var improvedTemplate = LlmTemplateRefinementHelper.ApplyRefinementSuggestions(originalTemplate, suggestions);

        foreach (var issue in commonIssues)
        {
            ApplyIssueSpecificFixes(improvedTemplate, issue);
        }

        return Task.FromResult<GeneratedScraperTemplate?>(improvedTemplate);
    }

    private static void ApplyIssueSpecificFixes(GeneratedScraperTemplate template, string issue)
    {
        switch (issue.ToLowerInvariant())
        {
            case "timeout_issues":
                if (template.Metadata != null)
                {
                    template.Metadata.RecommendedDelay = Math.Max(template.Metadata.RecommendedDelay, 5000);
                }
                break;

            case "selector_reliability":
                foreach (var field in template.Fields.Values ?? Enumerable.Empty<FieldExtractor>())
                {
                    AddRobustAlternativeSelectors(field);
                }
                break;

            case "javascript_dependency":
                if (template.Metadata != null)
                {
                    template.Metadata.RequiresJavaScript = true;
                    template.Metadata.RecommendedDelay = Math.Max(template.Metadata.RecommendedDelay, 3000);
                }
                break;
        }
    }

    private static void AddRobustAlternativeSelectors(FieldExtractor field)
    {
        field.AlternativeSelectors = field.AlternativeSelectors ?? new List<string>();

        var fieldNameLower = field.Name?.ToLowerInvariant() ?? "";

        var commonSelectors = new List<string>();

        if (fieldNameLower.Contains("price"))
        {
            commonSelectors.AddRange(new[]
            {
                $"[data-{fieldNameLower}]",
                $".{fieldNameLower}",
                $"#{fieldNameLower}",
                ".price-value",
                ".amount",
                ".cost"
            });
        }
        else if (fieldNameLower.Contains("title") || fieldNameLower.Contains("name"))
        {
            commonSelectors.AddRange(new[]
            {
                "h1",
                "h2",
                ".title",
                ".name",
                $"[data-{fieldNameLower}]"
            });
        }
        else
        {
            commonSelectors.AddRange(new[]
            {
                $"[data-{fieldNameLower}]",
                $".{fieldNameLower}",
                $"#{fieldNameLower}",
                $"[class*='{fieldNameLower}']"
            });
        }

        foreach (var selector in commonSelectors)
        {
            if (!field.AlternativeSelectors.Contains(selector) && field.Selector != selector)
            {
                field.AlternativeSelectors.Add(selector);
            }
        }

        // Limit to reasonable number of alternatives
        if (field.AlternativeSelectors.Count > 5)
        {
            field.AlternativeSelectors = field.AlternativeSelectors.Take(5).ToList();
        }
    }

    public static decimal CalculateNewConfidenceScore(decimal previousScore, int failureCount)
    {
        // Reduce confidence based on failure count, but not below a minimum threshold
        var reductionFactor = Math.Min(0.3m, failureCount * 0.05m);
        var newScore = previousScore * (1.0m - reductionFactor);

        // Ensure minimum confidence of 0.1 (10%)
        return Math.Max(0.1m, newScore);
    }
}
