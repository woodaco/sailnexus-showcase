using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Read-only discovery of LLM models installed on configured servers.
/// Speaks both Ollama (<c>/api/tags</c>) and OpenAI-compatible
/// (<c>/v1/models</c>) APIs and unions the results.
/// </summary>
public interface ILlmModelDiscoveryService
{
    /// <summary>
    /// Discovers models on all enabled servers without changing configuration.
    /// Falls back to <c>LlmServerModelConfig</c> cache when every server is offline.
    /// </summary>
    Task<List<DiscoveredModel>> DiscoverModelsAsync(CancellationToken ct = default);

    /// <summary>
    /// Probes a single server for installed models. Returns <c>null</c> if the server
    /// is unreachable, an empty list if it's reachable but has no models, or a populated
    /// list otherwise. Used by the registration pipeline so per-server timings can be
    /// recorded without re-probing.
    /// </summary>
    Task<List<DiscoveredModel>?> DiscoverModelsFromServerAsync(
        HttpClient client,
        LlmServer server,
        CancellationToken ct);
}
