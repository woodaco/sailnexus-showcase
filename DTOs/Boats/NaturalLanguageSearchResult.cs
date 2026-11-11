using SailNexus.DTOs.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Boats;

public class NaturalLanguageSearchResult
{
    public string OriginalQuery { get; set; } = "";

    public ExtractedSearchFilters ExtractedFilters { get; set; } = new();

    public SearchIntent SearchIntent { get; set; } = new();

    public List<string> SuggestedRefinements { get; set; } = new();

    public List<string> AlternativeSearches { get; set; } = new();

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public List<SearchAmbiguity> Ambiguities { get; set; } = new();

    public string EnhancedQuery { get; set; } = "";

    public string QueryComplexity { get; set; } = "";

    public ExtractionMetadata ExtractionMetadata { get; set; } = new();

    public List<SemanticSearchResultItem>? SemanticResults { get; set; }

    public bool SemanticSearchUsed { get; set; }

    public decimal SemanticConfidence { get; set; }

    /// <summary>
    /// True when the result is a fallback/estimate because the LLM analysis failed.
    /// Callers and UI should treat these values as unreliable.
    /// </summary>
    public bool IsEstimated { get; set; }
}

public class SemanticSearchResultItem
{
    public int BoatId { get; set; }

    public decimal SimilarityScore { get; set; }

    public string Title { get; set; } = "";

    public string Make { get; set; } = "";

    public string Model { get; set; } = "";

    public int Year { get; set; }

    public decimal Price { get; set; }

    public string Location { get; set; } = "";

    public string? ImageUrl { get; set; }
}