using System.Text.Json;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Pure helpers that build scraper-template artefacts (ExtractionConfig,
/// ScrapingBehavior, QualityRules, tags, domain optimizations) from an
/// <see cref="LlmAnalysisResult"/>. Previously private partial methods on
/// the LlmTemplateGenerationService god-class (Validation helpers).
/// </summary>
internal static class LlmTemplateBuilders
{
    public static Task<LlmAnalysisResult> ValidateAndRefineAnalysisAsync(LlmAnalysisResult analysis, string html)
    {
        // Validate selectors exist in HTML
        foreach (var field in analysis.Structure.DetectedFields.ToList())
        {
            if (!IsValidSelector(field.Selector, html))
            {
                field.Confidence *= 0.5; // Reduce confidence for invalid selectors
                field.AlternativeSelectors = SuggestAlternativeSelectors(field.Name, html);
            }
        }

        analysis.Structure.DetectedFields.RemoveAll(f => f.Confidence < 0.2);

        // Recalculate overall confidence
        analysis.ConfidenceScore = LlmTemplateResponseParser.CalculateConfidenceScore(new Dictionary<string, object>
        {
            ["detectedFields"] = JsonSerializer.SerializeToElement(analysis.Structure.DetectedFields)
        });

        return Task.FromResult(analysis);
    }

    private static bool IsValidSelector(string selector, string html)
    {
        try
        {
            // Basic validation - check if selector pattern exists in HTML
            return !string.IsNullOrEmpty(selector) &&
                   (html.Contains(selector.Split(' ')[0].Replace(".", "").Replace("#", "")) ||
                    html.Contains($"class=\"{selector.Replace(".", "")}\"") ||
                    html.Contains($"id=\"{selector.Replace("#", "")}\""));
        }
        catch
        {
            return false;
        }
    }

    private static List<string> SuggestAlternativeSelectors(string fieldName, string html)
    {
        var alternatives = new List<string>();

        // Common patterns for different field types
        var patterns = fieldName.ToLower() switch
        {
            "title" => new[] { ".title", ".name", ".heading", "h1", "h2", "h3", "[data-title]" },
            "price" => new[] { ".price", ".cost", ".amount", "[data-price]", ".currency" },
            "location" => new[] { ".location", ".address", ".city", "[data-location]" },
            "year" => new[] { ".year", "[data-year]", ".date" },
            "make" => new[] { ".make", ".brand", ".manufacturer", "[data-make]" },
            "model" => new[] { ".model", "[data-model]" },
            "length" => new[] { ".length", ".size", "[data-length]", ".dimensions" },
            _ => new[] { $".{fieldName}", $"[data-{fieldName}]", $".{fieldName.Replace(" ", "-")}" }
        };

        foreach (var pattern in patterns)
        {
            if (html.Contains(pattern.Replace(".", "class=\"").Replace("]", "\"")) ||
                html.Contains(pattern.Replace("[", "").Replace("]", "=")))
            {
                alternatives.Add(pattern);
            }
        }

        return alternatives.Take(3).ToList();
    }

    public static ExtractionConfiguration CreateExtractionConfig(LlmAnalysisResult analysis)
    {
        var config = new ExtractionConfiguration
        {
            Container = analysis.Structure.ContainerSelector
        };

        foreach (var field in analysis.Structure.DetectedFields)
        {
            config.Fields[field.Name] = new FieldExtractor
            {
                Selector = field.Selector,
                Attribute = GetAttributeForDataType(field.DataType),
                DataType = field.DataType,
                IsRequired = field.IsRequired,
                Fallbacks = field.AlternativeSelectors,
                DefaultValue = GetDefaultValue(field.Name)
            };
        }

        if (analysis.Structure.Pagination.HasPagination)
        {
            config.Pagination = new PaginationConfig
            {
                Enabled = true,
                Type = analysis.Structure.Pagination.Type,
                NextSelector = analysis.Structure.Pagination.NextButtonSelector,
                MaxPages = 50,
                DelayBetweenPages = 3000
            };
        }

        return config;
    }

    private static string GetAttributeForDataType(string dataType)
    {
        return dataType.ToLower() switch
        {
            "url" => "href",
            "image" => "src",
            "link" => "href",
            _ => "textContent"
        };
    }

    private static string GetDefaultValue(string fieldName)
    {
        return fieldName.ToLower() switch
        {
            "price" => "0",
            "year" => "0",
            "length" => "0",
            _ => ""
        };
    }

    public static ScrapingBehavior CreateScrapingBehavior(LlmAnalysisResult analysis, string domain)
    {
        var behavior = new ScrapingBehavior();

        // Adjust behavior based on detected framework and domain
        if (analysis.Structure.Framework.Contains("React") || analysis.Structure.Framework.Contains("Vue"))
        {
            behavior.DelayMin = 3000;
            behavior.DelayMax = 6000;
            behavior.AntiDetectionLevel = 3;
        }

        // Domain-specific adjustments
        switch (domain.ToLower())
        {
            case var d when d.Contains("yachtworld"):
                behavior.UseProxy = true;
                behavior.AntiDetectionLevel = 3;
                behavior.CustomHeaders["Accept"] = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
                break;

            case var d when d.Contains("boattrader"):
                behavior.DelayMin = 4000;
                behavior.DelayMax = 7000;
                behavior.SessionRotationInterval = 25;
                break;
        }

        return behavior;
    }

    public static QualityRules CreateQualityRules(LlmAnalysisResult analysis)
    {
        var rules = new QualityRules();

        foreach (var field in analysis.Structure.DetectedFields.Where(f => f.IsRequired))
        {
            rules.RequiredFields.Add(field.Name);

            switch (field.Name.ToLower())
            {
                case "price":
                    rules.FieldValidation.Add(new ValidationRule
                    {
                        FieldName = field.Name,
                        Type = ValidationType.PriceFormat,
                        Pattern = @"[\d,.]+"
                    });
                    break;

                case "year":
                    rules.FieldValidation.Add(new ValidationRule
                    {
                        FieldName = field.Name,
                        Type = ValidationType.NumericRange,
                        MinValue = 1950,
                        MaxValue = DateTime.Now.Year + 2
                    });
                    break;

                case "url":
                    rules.FieldValidation.Add(new ValidationRule
                    {
                        FieldName = field.Name,
                        Type = ValidationType.UrlFormat
                    });
                    break;
            }
        }

        rules.DeduplicationFields.AddRange(new[] { "url", "title", "price" });
        rules.MinItemsPerPage = Math.Max(1, analysis.Structure.EstimatedItemCount / 10);
        rules.MaxItemsPerPage = analysis.Structure.EstimatedItemCount * 2;

        return rules;
    }

    public static List<string> GenerateTemplateTags(string domain, string scraperType)
    {
        var tags = new List<string> { "auto-generated", "llm-powered", scraperType.ToLower() };

        if (domain.Contains("yacht"))
            tags.Add("luxury");
        if (domain.Contains("sailboat"))
            tags.Add("sailing");
        if (domain.Contains(".com"))
            tags.Add("commercial");

        return tags;
    }

    public static GeneratedScraperTemplate ApplyDomainSpecificOptimizations(GeneratedScraperTemplate template, string domain)
    {
        switch (domain.ToLower())
        {
            case var d when d.Contains("yachtworld"):
                // YachtWorld specific optimizations
                template.ExtractionConfig.Fields["specifications"] = new FieldExtractor
                {
                    Selector = ".boat-specs-table tr",
                    DataType = "array",
                    IsArray = true,
                    Separator = "|"
                };
                break;

            case var d when d.Contains("boattrader"):
                // BoatTrader specific optimizations
                template.ExtractionConfig.Fields["dealer"] = new FieldExtractor
                {
                    Selector = ".dealer-name",
                    DataType = "text"
                };
                break;
        }

        return template;
    }
}
