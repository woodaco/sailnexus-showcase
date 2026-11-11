using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Extraction strategy configuration DTO matching Python LLMExtractionStrategy
/// </summary>
public class ExtractionStrategyDto
{
    [JsonPropertyName("provider")]
    public string Provider { get; set; } = "local";

    [JsonPropertyName("model")]
    public string Model { get; set; } = "";

    [JsonPropertyName("base_url")]
    public string BaseUrl { get; set; } = "";

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; } = 0.1;

    [JsonPropertyName("instruction")]
    public string Instruction { get; set; } = "";

    [JsonPropertyName("extraction_schema")]
    public object? Schema { get; set; }

    /// <summary>
    /// Create a DTO from an LLMExtractionStrategy entity
    /// </summary>
    public static ExtractionStrategyDto FromStrategy(LLMExtractionStrategy strategy)
    {
        return new ExtractionStrategyDto
        {
            Provider = strategy.Provider,
            Model = strategy.Model,
            BaseUrl = strategy.BaseUrl,
            Temperature = strategy.Temperature,
            Instruction = strategy.Instruction,
            Schema = strategy.Schema
        };
    }
}