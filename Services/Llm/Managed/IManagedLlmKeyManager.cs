namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// API-key rotation for managed LLM instances. Narrow slice of the former
/// IManagedLlmOrchestrator god-interface (T-0688 wave-0).
/// </summary>
public interface IManagedLlmKeyManager
{
    /// <summary>
    /// Generate a new API key for the instance's LlmServer row, persist it,
    /// return the plaintext for one-time display, and restart the container
    /// so it picks up the new key. The old key is immediately invalidated on
    /// the Python router side once the LlmServer row saves and Python polls
    /// (or the config-reload webhook fires).
    /// </summary>
    Task<string> RotateApiKeyAsync(int id, CancellationToken ct = default);
}
