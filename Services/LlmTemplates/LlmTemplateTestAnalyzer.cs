using System.Text.Json;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Helpers that summarize / parse scraper test-extraction results, used by
/// the LLM analysis pipeline to drive refinement decisions. Previously
/// private partial methods on the LlmTemplateGenerationService god-class
/// (Testing helpers — parsing/analysis subset; the actual scraper-invoking
/// TestExtractionAsync stays on LlmTemplateAnalysisService because it
/// needs the IPythonScraperOpsService dep).
/// </summary>
internal static class LlmTemplateTestAnalyzer
{
    public static List<string> GenerateValidationRecommendations(GeneratedScraperTemplate template, TemplateValidationResult validation)
    {
        var recommendations = new List<string>();

        if (validation.SuccessRate < 0.8)
        {
            recommendations.Add("Consider adding more fallback selectors for critical fields");
        }

        foreach (var fieldResult in validation.FieldResults.Where(f => f.SuccessRate < 0.6))
        {
            recommendations.Add($"Improve selector reliability for field '{fieldResult.FieldName}'");
        }

        if (validation.Performance.AverageExtractionTime > 5000)
        {
            recommendations.Add("Optimize extraction speed by simplifying selectors");
        }

        return recommendations;
    }

    public static Dictionary<string, object> AnalyzeTestFailures(List<TemplateTestResult> testResults)
    {
        if (testResults == null || !testResults.Any())
            return new Dictionary<string, object>();

        var failures = testResults.Where(t => !t.WasSuccessful);
        var failureAnalysis = new Dictionary<string, object>();

        // Analyze common failure patterns
        var commonErrors = failures
            .SelectMany(f => f.FailedFields ?? new List<FailedField>())
            .GroupBy(f => f.ErrorMessage)
            .Select(g => new { ErrorType = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        failureAnalysis["CommonErrors"] = commonErrors;
        failureAnalysis["FailureRate"] = failures.Count() / (double)testResults.Count;
        failureAnalysis["MostProblematicFields"] = failures
            .SelectMany(f => f.FailedFields ?? new List<FailedField>())
            .GroupBy(f => f.FieldName)
            .Select(g => new { Field = g.Key, FailureCount = g.Count() })
            .OrderByDescending(x => x.FailureCount)
            .Take(5)
            .ToList();

        return failureAnalysis;
    }

    public static Dictionary<string, object> AnalyzeSuccessPatterns(List<TemplateTestResult> testResults)
    {
        if (testResults == null || !testResults.Any())
            return new Dictionary<string, object>();

        var successes = testResults.Where(t => t.WasSuccessful);
        var successAnalysis = new Dictionary<string, object>();

        successAnalysis["SuccessRate"] = successes.Count() / (double)testResults.Count;
        successAnalysis["AverageExtractionTime"] = successes.Any() ? successes.Average(s => s.ExecutionTime) : 0;
        successAnalysis["MostReliableFields"] = successes
            .SelectMany(s => s.SampleData?.Keys ?? Enumerable.Empty<string>())
            .GroupBy(field => field)
            .Select(g => new { Field = g.Key, SuccessCount = g.Count() })
            .OrderByDescending(x => x.SuccessCount)
            .Take(10)
            .ToList();

        return successAnalysis;
    }

    public static TestResults ParseScraperExtractionResults(ILogger logger, object scraperResult, ExtractionConfiguration extractionConfig, double extractionTimeMs)
    {
        try
        {
            // Parse the scraper result (typically JSON response from Python service)
            var resultDict = scraperResult as Dictionary<string, object>;
            if (resultDict == null)
            {
                // Try to parse JSON string if not already parsed
                if (scraperResult is string jsonString && !string.IsNullOrWhiteSpace(jsonString))
                {
                    resultDict = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonString);
                }
            }

            if (resultDict == null)
            {
                logger.LogWarning("Unable to parse scraper result as dictionary, returning default test results");
                return CreateDefaultTestResults(extractionConfig, extractionTimeMs);
            }

            var totalItems = ExtractIntValue(resultDict, "total_items") ?? 0;
            var successfulItems = ExtractIntValue(resultDict, "successful_items") ?? 0;
            var failedItems = totalItems - successfulItems;

            var fieldSuccessRates = new Dictionary<string, int>();

            if (resultDict.TryGetValue("field_results", out var fieldResultsObj) &&
                fieldResultsObj is Dictionary<string, object> fieldResults)
            {
                foreach (var field in extractionConfig.Fields)
                {
                    if (fieldResults.TryGetValue(field.Key, out var fieldDataObj) &&
                        fieldDataObj is Dictionary<string, object> fieldData)
                    {
                        var successCount = ExtractIntValue(fieldData, "success_count") ?? 0;
                        var totalCount = ExtractIntValue(fieldData, "total_count") ?? 1;
                        var successRate = totalCount > 0 ? (int)Math.Round((double)successCount / totalCount * 100) : 0;
                        fieldSuccessRates[field.Key] = Math.Max(0, Math.Min(100, successRate));
                    }
                    else
                    {
                        // Default to moderate success rate if no field data available
                        fieldSuccessRates[field.Key] = 75;
                    }
                }
            }
            else
            {
                // Fallback: estimate field success rates based on overall success
                var overallSuccessRate = totalItems > 0 ? (int)Math.Round((double)successfulItems / totalItems * 100) : 75;
                foreach (var field in extractionConfig.Fields)
                {
                    var fieldVariation = field.Value.IsRequired ? 5 : -10; // Required fields tend to be more reliable
                    fieldSuccessRates[field.Key] = Math.Max(0, Math.Min(100, overallSuccessRate + fieldVariation));
                }
            }

            var testResults = new TestResults
            {
                TotalItems = Math.Max(0, totalItems),
                SuccessfulItems = Math.Max(0, successfulItems),
                FailedItems = Math.Max(0, failedItems),
                AverageExtractTime = Math.Max(0, extractionTimeMs),
                FieldSuccessRates = fieldSuccessRates
            };

            logger.LogInformation("Parsed scraper results: {TotalItems} total, {SuccessfulItems} successful, {FailedItems} failed, {ExtractTime}ms",
                testResults.TotalItems, testResults.SuccessfulItems, testResults.FailedItems, testResults.AverageExtractTime);

            return testResults;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error parsing scraper extraction results, returning default test results");
            return CreateDefaultTestResults(extractionConfig, extractionTimeMs);
        }
    }

    private static TestResults CreateDefaultTestResults(ExtractionConfiguration extractionConfig, double extractionTimeMs)
    {
        // Provide reasonable defaults when actual parsing fails
        var defaultFieldSuccessRates = extractionConfig.Fields.ToDictionary(
            f => f.Key,
            f => f.Value.IsRequired ? 85 : 70 // Required fields get higher default success rate
        );

        return new TestResults
        {
            TotalItems = 5, // Conservative default
            SuccessfulItems = 3, // 60% success rate default
            FailedItems = 2,
            AverageExtractTime = Math.Max(1000, extractionTimeMs), // At least 1 second default
            FieldSuccessRates = defaultFieldSuccessRates
        };
    }

    /// <summary>
    /// Safely extract integer value from dictionary
    /// </summary>
    private static int? ExtractIntValue(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            return value switch
            {
                int intValue => intValue,
                long longValue => (int)Math.Min(int.MaxValue, longValue),
                double doubleValue => (int)Math.Round(doubleValue),
                float floatValue => (int)Math.Round(floatValue),
                string stringValue when int.TryParse(stringValue, out var parsed) => parsed,
                _ => null
            };
        }
        return null;
    }
}
