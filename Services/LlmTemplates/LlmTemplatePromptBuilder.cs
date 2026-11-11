using System.Text.Json;
using System.Text.RegularExpressions;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Pure prompt-string construction for the LLM-template services.
/// Previously private partial methods on the LlmTemplateGenerationService
/// god-class. Extracted to a static helper because every prompt builder is
/// a pure function of its inputs — no DI dependencies, no logger usage.
/// </summary>
internal static class LlmTemplatePromptBuilder
{
    public static string CreateStructureAnalysisPrompt(string html, string url, string domain)
    {
        // Truncate HTML to avoid token limits while keeping structure
        var truncatedHtml = TruncateHtmlForAnalysis(html);

        return $@"Analyze this sailboat/boat listing website HTML structure and extract key information:

URL: {url}
Domain: {domain}

HTML Sample:
```html
{truncatedHtml}
```

Provide analysis in JSON format:
{{
  ""layoutType"": ""grid|list|cards"",
  ""containerSelector"": ""main container CSS selector"",
  ""detectedFields"": [
    {{
      ""name"": ""title|price|location|year|make|model|length|description"",
      ""selector"": ""CSS selector"",
      ""dataType"": ""text|price|number|url|date"",
      ""confidence"": 0.0-1.0,
      ""sampleValue"": ""example value found""
    }}
  ],
  ""pagination"": {{
    ""hasPagination"": true/false,
    ""nextSelector"": ""selector for next button"",
    ""type"": ""numbered|button|infinite|loadMore""
  }},
  ""imageSelectors"": [""img selectors""],
  ""linkSelectors"": [""link selectors""],
  ""estimatedItemCount"": number,
  ""framework"": ""React|Vue|vanilla|unknown"",
  ""patterns"": [""detected patterns""],
  ""recommendations"": [""optimization suggestions""]
}}

Focus on:
1. Boat/yacht listing containers
2. Price, title, location, specifications
3. Image galleries
4. Navigation/pagination
5. Data quality indicators
6. Anti-bot measures detected";
    }

    public static string TruncateHtmlForAnalysis(string html, int maxLength = 8000)
    {
        if (html.Length <= maxLength)
            return html;

        // Try to keep important sections
        var patterns = new[]
        {
            @"<div[^>]*class=""[^""]*listing[^""]*""[^>]*>.*?</div>",
            @"<article[^>]*>.*?</article>",
            @"<div[^>]*class=""[^""]*card[^""]*""[^>]*>.*?</div>",
            @"<div[^>]*class=""[^""]*item[^""]*""[^>]*>.*?</div>"
        };

        var importantSections = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = Regex.Matches(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            importantSections.AddRange(matches.Cast<Match>().Take(3).Select(m => m.Value));
        }

        if (importantSections.Any())
        {
            var combined = string.Join("\n", importantSections);
            if (combined.Length <= maxLength)
                return combined;
        }

        return html.Substring(0, maxLength) + "... [truncated]";
    }

    public static string CreateRefinementPrompt(GeneratedScraperTemplate template, Dictionary<string, object> failures, Dictionary<string, object> successes)
    {
        var templateJson = JsonSerializer.Serialize(template, new JsonSerializerOptions { WriteIndented = true });

        return $@"Analyze this scraper template and suggest improvements based on test results:

TEMPLATE:
{templateJson}

FAILURE ANALYSIS:
{JsonSerializer.Serialize(failures, new JsonSerializerOptions { WriteIndented = true })}

SUCCESS PATTERNS:
{JsonSerializer.Serialize(successes, new JsonSerializerOptions { WriteIndented = true })}

Provide specific recommendations to:
1. Fix failing selectors by analyzing DOM structure changes
2. Improve reliability of extraction
3. Optimize performance for slow extractions
4. Add fallback selectors for problematic fields
5. Enhance data validation and transformation

Return improved template configuration with explanations for each change.";
    }

    public static string CreateDataTypeSchemaPrompt(string html, string dataType)
    {
        return $@"Analyze this HTML content and create an extraction schema for {dataType} data:

HTML SAMPLE:
{html.Substring(0, Math.Min(html.Length, 2000))}...

Generate extraction patterns for common {dataType} fields in sailboat listings.
Focus on reliable selectors that work across different layouts.
Include validation rules and data transformation patterns.

Return JSON schema with field definitions, selectors, and validation rules.";
    }

    public static string CreateRefinementPromptFromFailures(LlmGeneratedTemplate template, List<ScrapingFailureReport> failures, Dictionary<string, object>? analysis)
    {
        var failureDetails = string.Join("\n", failures.Take(5).Select(f =>
            $"- {f.ErrorType}: {f.ErrorMessage} (Field: {f.FieldName ?? "N/A"})"));

        return $@"Improve this scraper template based on {failures.Count} reported failures:

ORIGINAL TEMPLATE:
{template.GeneratedTemplateJson}

FAILURE ANALYSIS:
{JsonSerializer.Serialize(analysis, new JsonSerializerOptions { WriteIndented = true })}

RECENT FAILURES:
{failureDetails}

Suggest specific improvements to:
1. Fix failing selectors
2. Add robust fallback mechanisms
3. Handle dynamic content loading
4. Improve error resilience
5. Optimize extraction performance

Return an improved template configuration with detailed explanations.";
    }
}
