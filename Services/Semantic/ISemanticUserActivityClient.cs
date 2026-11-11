using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// User-side write paths against the Python semantic engine — telemetry
/// for recommendation-model learning and the per-boat investment
/// analysis. Carved off the legacy ISemanticRecommendationClient
/// god-interface during T-0688.
/// </summary>
public interface ISemanticUserActivityClient
{
    Task<bool> TrackUserInteractionAsync(
        string userId,
        string interactionType,
        Dictionary<string, object> interactionData,
        CancellationToken cancellationToken = default);

    Task<PythonInvestmentAnalysis> AnalyzeInvestmentAsync(
        int boatId,
        string? userId = null,
        CancellationToken cancellationToken = default);
}
