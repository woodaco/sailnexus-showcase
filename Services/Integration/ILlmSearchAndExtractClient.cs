using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Integration;

/// <summary>
/// Narrow Python-LLM client for search/extraction calls: natural language
/// query translation, scraper data extraction, and tool-calling boat
/// research. Split out of the old god IPythonLlmClient (T-0688 Wave C).
/// </summary>
public interface ILlmSearchAndExtractClient
{
    Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, int userId);

    Task<string> ExtractDataAsync(string html, string extractionTemplate);

    /// <summary>
    /// Research a boat using tool-calling to search forums, reviews, and external sources.
    /// Uses the Python service's /api/v1/llm/research-boat endpoint with 6 research tools:
    /// web_search, search_sailing_forums, search_boat_reviews, search_manufacturer_info,
    /// search_boat_history, and search_market_data.
    /// </summary>
    /// <param name="request">Request with boat info and research options</param>
    /// <returns>Research response containing summary, sources searched, tool calls, and results</returns>
    Task<BoatResearchResponse> ResearchBoatAsync(BoatResearchRequest request);
}
