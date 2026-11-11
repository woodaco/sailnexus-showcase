using System.Text.Json;
using System.Text.RegularExpressions;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Pure JSON-parsing helpers for LLM analysis responses. Previously private
/// partial methods on the LlmTemplateGenerationService god-class (Parsing
/// helpers). Logger flows in through method parameters when needed; no DI.
/// </summary>
internal static class LlmTemplateResponseParser
{
    public static LlmAnalysisResult ParseLlmAnalysisResponse(ILogger logger, string llmResponse, string url, string domain)
    {
        try
        {
            // Extract JSON from response
            var jsonMatch = Regex.Match(llmResponse, @"\{.*\}", RegexOptions.Singleline);
            if (!jsonMatch.Success)
            {
                throw new InvalidOperationException("No valid JSON found in LLM response");
            }

            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                AllowTrailingCommas = true
            };

            var analysisData = JsonSerializer.Deserialize<Dictionary<string, object>?>(jsonMatch.Value, jsonOptions);

            if (analysisData == null)
            {
                return new LlmAnalysisResult
                {
                    Success = false,
                    Url = url,
                    Domain = domain,
                    ErrorMessage = "Deserialized analysis data is null"
                };
            }

            var result = new LlmAnalysisResult
            {
                Success = true,
                Url = url,
                Domain = domain,
                Structure = ParseWebsiteStructure(analysisData!),
                ExtractedSchema = ParseExtractedSchema(analysisData),
                DetectedPatterns = ExtractStringArray(analysisData, "patterns"),
                Recommendations = ExtractStringArray(analysisData, "recommendations"),
                ConfidenceScore = CalculateConfidenceScore(analysisData)
            };

            return result;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse LLM analysis response");
            return new LlmAnalysisResult
            {
                Success = false,
                Url = url,
                Domain = domain,
                ErrorMessage = "Failed to parse LLM response: " + ex.Message
            };
        }
    }

    private static WebsiteStructureAnalysis ParseWebsiteStructure(Dictionary<string, object>? data)
    {
        var structure = new WebsiteStructureAnalysis();

        if (data!.TryGetValue("layoutType", out var layoutType))
            structure.LayoutType = layoutType.ToString() ?? "";

        if (data.TryGetValue("containerSelector", out var container))
            structure.ContainerSelector = container.ToString() ?? "";

        if (data.TryGetValue("estimatedItemCount", out var count))
            structure.EstimatedItemCount = Convert.ToInt32(count);

        if (data.TryGetValue("framework", out var framework))
            structure.Framework = framework.ToString() ?? "";

        if (data.TryGetValue("detectedFields", out var fieldsObj) && fieldsObj is JsonElement fieldsElement)
        {
            structure.DetectedFields = ParseDetectedFields(fieldsElement);
        }

        if (data.TryGetValue("pagination", out var paginationObj) && paginationObj is JsonElement paginationElement)
        {
            structure.Pagination = ParsePaginationInfo(paginationElement);
        }

        structure.ImageSelectors = ExtractStringArray(data, "imageSelectors");
        structure.LinkSelectors = ExtractStringArray(data, "linkSelectors");

        return structure;
    }

    private static List<DetectedField> ParseDetectedFields(JsonElement fieldsElement)
    {
        var fields = new List<DetectedField>();

        if (fieldsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var fieldElement in fieldsElement.EnumerateArray())
            {
                var field = new DetectedField();

                if (fieldElement.TryGetProperty("name", out var name))
                    field.Name = name.GetString() ?? "";
                if (fieldElement.TryGetProperty("selector", out var selector))
                    field.Selector = selector.GetString() ?? "";
                if (fieldElement.TryGetProperty("dataType", out var dataType))
                    field.DataType = dataType.GetString() ?? "";
                if (fieldElement.TryGetProperty("confidence", out var confidence))
                    field.Confidence = confidence.GetDouble();
                if (fieldElement.TryGetProperty("sampleValue", out var sample))
                    field.SampleValue = sample.GetString() ?? "";

                field.IsRequired = field.Name.ToLower() is "title" or "price" or "url";
                fields.Add(field);
            }
        }

        return fields;
    }

    private static PaginationInfo ParsePaginationInfo(JsonElement paginationElement)
    {
        var pagination = new PaginationInfo();

        if (paginationElement.TryGetProperty("hasPagination", out var hasPagination))
            pagination.HasPagination = hasPagination.GetBoolean();
        if (paginationElement.TryGetProperty("nextSelector", out var nextSelector))
            pagination.NextButtonSelector = nextSelector.GetString() ?? "";
        if (paginationElement.TryGetProperty("type", out var type))
        {
            var typeStr = type.GetString()?.ToLower();
            pagination.Type = typeStr switch
            {
                "numbered" => PaginationType.NumberedPages,
                "button" => PaginationType.NextButton,
                "infinite" => PaginationType.InfiniteScroll,
                "loadmore" => PaginationType.LoadMore,
                _ => PaginationType.None
            };
        }

        return pagination;
    }

    private static ExtractionSchema ParseExtractedSchema(Dictionary<string, object> data)
    {
        var schema = new ExtractionSchema();

        if (data.TryGetValue("containerSelector", out var container))
            schema.Container = container.ToString() ?? "";

        if (data.TryGetValue("detectedFields", out var fieldsObj) && fieldsObj is JsonElement fieldsElement)
        {
            var detectedFields = ParseDetectedFields(fieldsElement);
            foreach (var field in detectedFields)
            {
                schema.Fields[field.Name] = new FieldSelector
                {
                    Selector = field.Selector,
                    DataType = field.DataType,
                    IsRequired = field.IsRequired,
                    Attribute = field.DataType == "url" ? "href" :
                        field.DataType == "image" ? "src" : "textContent"
                };

                if (field.IsRequired)
                    schema.RequiredFields.Add(field.Name);
                else
                    schema.OptionalFields.Add(field.Name);
            }
        }

        return schema;
    }

    public static List<string> ExtractStringArray(Dictionary<string, object> data, string key)
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                return element.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString() ?? "")
                    .ToList();
            }
        }
        return new List<string>();
    }

    public static double CalculateConfidenceScore(Dictionary<string, object>? data)
    {
        if (data!.TryGetValue("detectedFields", out var fieldsObj) && fieldsObj is JsonElement fieldsElement)
        {
            var detectedFields = ParseDetectedFields(fieldsElement);
            if (detectedFields.Any())
            {
                var avgConfidence = detectedFields.Average(f => f.Confidence);
                var requiredFieldCount = detectedFields.Count(f => f.IsRequired);
                var requiredFieldBonus = Math.Min(requiredFieldCount * 0.1, 0.3);
                return Math.Min(avgConfidence + requiredFieldBonus, 1.0);
            }
        }
        return 0.5; // Default confidence
    }

    public static ExtractionSchema ParseSchemaResponse(ILogger logger, string response)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(response))
                return new ExtractionSchema();

            // Try to parse JSON response
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                var jsonText = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
                return JsonSerializer.Deserialize<ExtractionSchema>(jsonText) ?? new ExtractionSchema();
            }

            // Fallback to basic schema
            return new ExtractionSchema
            {
                Fields = new Dictionary<string, FieldSelector>
                {
                    ["title"] = new FieldSelector { Selector = "h1, .title", DataType = "string", IsRequired = true },
                    ["price"] = new FieldSelector { Selector = ".price, [data-price]", DataType = "decimal", IsRequired = true }
                }
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error parsing schema response");
            return new ExtractionSchema();
        }
    }
}
