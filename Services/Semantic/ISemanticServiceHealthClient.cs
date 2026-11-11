using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Readiness + embedding-collection health surface against the Python
/// semantic engine. Narrowest of the four T-0688 carve-outs of the
/// legacy ISemanticRecommendationClient god-interface — callers like
/// <c>HealthCheckService</c> that only need the readiness probe should
/// take this and nothing else.
/// </summary>
public interface ISemanticServiceHealthClient
{
    Task<bool> IsServiceReadyAsync();

    Task<PythonEmbeddingHealthResponse> GetEmbeddingHealthAsync(
        CancellationToken cancellationToken = default);

    Task<PythonReindexResponse> ReindexEmbeddingsAsync(
        string collectionName = "sailboat_listings",
        CancellationToken cancellationToken = default);
}
