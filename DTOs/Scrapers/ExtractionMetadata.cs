using SailNexus.DTOs.Common;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

public class ExtractionMetadata
{
    [JsonPropertyName("processingTime")]
    public double ProcessingTimeMs { get; set; }

    [JsonPropertyName("extractionMethod")]
    public string ExtractionMethod { get; set; } = "";

    [JsonPropertyName("languageDetected")]
    public string LanguageDetected { get; set; } = "";

    [JsonPropertyName("complexityScore")]
    [Range(0, 100)]
    public int ComplexityScore { get; set; }

    [JsonPropertyName("entityRecognition")]
    public List<RecognizedEntity> EntityRecognition { get; set; } = new();

    [JsonPropertyName("sentimentAnalysis")]
    public SentimentAnalysis SentimentAnalysis { get; set; } = new();
}