namespace SailNexus.Services.Configuration;

/// <summary>
/// Detects the embedding vector dimension of a model by issuing a single
/// probe request to either Ollama (<c>/api/embeddings</c>) or
/// OpenAI-compatible (<c>/v1/embeddings</c>) endpoints.
/// </summary>
public interface ILlmEmbeddingDimensionDetector
{
    /// <summary>
    /// Returns the detected dimension, or <c>null</c> if neither endpoint
    /// responded with a valid embedding payload.
    /// </summary>
    Task<int?> DetectEmbeddingDimensionAsync(
        string serverUrl,
        string modelName,
        CancellationToken ct = default);
}
