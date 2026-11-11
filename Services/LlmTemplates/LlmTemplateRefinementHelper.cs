using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Shared helpers for applying LLM-suggested refinements to a generated
/// template. Used by both <see cref="ILlmTemplateAnalysisService"/>
/// (RefineExtractionSchemaAsync) and <see cref="ILlmTemplateAdaptiveService"/>
/// (AdaptiveTemplateUpdateAsync). Previously private partial methods on
/// the LlmTemplateGenerationService god-class.
/// </summary>
internal static class LlmTemplateRefinementHelper
{
    public static GeneratedScraperTemplate ApplyRefinementSuggestions(GeneratedScraperTemplate template, string suggestions)
    {
        var refinedTemplate = new GeneratedScraperTemplate
        {
            Name = template.Name,
            Description = template.Description,
            TargetUrl = template.TargetUrl,
            TargetDomain = template.TargetDomain,
            ExtractionConfig = template.ExtractionConfig ?? new ExtractionConfiguration(),
            Behavior = template.Behavior ?? new ScrapingBehavior(),
            Quality = template.Quality ?? new QualityRules(),
            Pagination = template.Pagination ?? new PaginationConfig(),
            Metadata = template.Metadata ?? new TemplateMetadata()
        };

        // Apply improvements based on LLM suggestions
        ApplyImprovementsFromSuggestions(refinedTemplate, suggestions);

        return refinedTemplate;
    }

    private static void ApplyImprovementsFromSuggestions(GeneratedScraperTemplate template, string suggestions)
    {
        if (string.IsNullOrWhiteSpace(suggestions))
            return;

        // Simple improvements based on common patterns in suggestions

        if (suggestions.Contains("alternative selector", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var field in template.Fields.Values ?? Enumerable.Empty<FieldExtractor>())
            {
                if (field.AlternativeSelectors?.Count < 2)
                {
                    field.AlternativeSelectors = field.AlternativeSelectors ?? new List<string>();

                    if (field.Name.Contains("price", StringComparison.OrdinalIgnoreCase))
                    {
                        field.AlternativeSelectors.AddRange(new[] { ".price-value", "[data-price]", ".cost" });
                    }
                    else if (field.Name.Contains("title", StringComparison.OrdinalIgnoreCase))
                    {
                        field.AlternativeSelectors.AddRange(new[] { "h1", ".title", ".listing-title", "[data-title]" });
                    }
                }
            }
        }

        // Improve delay settings if performance issues mentioned
        if (suggestions.Contains("slow", StringComparison.OrdinalIgnoreCase) ||
            suggestions.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            if (template.Metadata != null)
            {
                template.Metadata.RecommendedDelay = Math.Max(template.Metadata.RecommendedDelay, 3000);
            }

            if (template.Pagination != null)
            {
                template.Pagination.WaitBetweenPages = Math.Max(template.Pagination.WaitBetweenPages, 2000);
            }
        }

        if (suggestions.Contains("validation", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var field in template.Fields.Values ?? Enumerable.Empty<FieldExtractor>())
            {
                if (field.ValidationRule == null)
                {
                    field.ValidationRule = CreateValidationRuleForField(field.Name, field.DataType);
                }
            }
        }
    }

    private static ValidationRule CreateValidationRuleForField(string fieldName, string dataType)
    {
        var field = fieldName.ToLower();
        var type = dataType.ToLower();

        if (field.Contains("price") && type == "decimal")
        {
            return new ValidationRule
            {
                FieldName = fieldName,
                Type = ValidationType.RegexMatch,
                Pattern = @"^\$?[\d,]+\.?\d*$",
                ErrorMessage = "Price must be a valid currency amount"
            };
        }

        if (field.Contains("year") && type == "int")
        {
            return new ValidationRule
            {
                FieldName = fieldName,
                Type = ValidationType.RangeCheck,
                MinValue = 1950,
                MaxValue = DateTime.Now.Year + 2,
                ErrorMessage = "Year must be between 1950 and current year + 2"
            };
        }

        if (field.Contains("length") && type == "decimal")
        {
            return new ValidationRule
            {
                FieldName = fieldName,
                Type = ValidationType.RangeCheck,
                MinValue = 10,
                MaxValue = 200,
                ErrorMessage = "Length must be between 10 and 200 feet"
            };
        }

        return new ValidationRule
        {
            FieldName = fieldName,
            Type = ValidationType.NotEmpty,
            ErrorMessage = $"{fieldName} cannot be empty"
        };
    }

    public static string IncrementVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return "1.0";

        var parts = version.Split('.');
        if (parts.Length >= 2 && int.TryParse(parts[1], out var minor))
        {
            return $"{parts[0]}.{minor + 1}";
        }

        return $"{version}.1";
    }
}
