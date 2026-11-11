using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Services.Integration;

/// <summary>
/// Narrow Python-LLM client for raw text generation + image-grounded boat
/// condition + market-prediction calls. Split out of the old god
/// IPythonLlmClient (T-0688 Wave C) so callers that only need text
/// generation (LlmTemplate services, HealthManager probes,
/// RecommendationManager prompts, ScraperDashboardController test prompt)
/// no longer depend on the entire LLM API surface.
/// </summary>
public interface ILlmGenerationClient
{
    /// <summary>
    /// Generates text using the LLM.
    /// Returns a result object distinguishing success from failure.
    /// </summary>
    Task<LlmGenerationResult> GenerateTextAsync(string prompt, int maxTokens, float temperature, CancellationToken cancellationToken = default);

    Task<BoatConditionAnalysis> AnalyzeBoatConditionFromImagesAsync(List<string> imageUrls, string description, CancellationToken cancellationToken = default);

    Task<MarketPredictionAnalysis> GenerateMarketPredictionAsync(string make, string model, int year, decimal price, CancellationToken cancellationToken = default);
}
