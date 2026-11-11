namespace SailNexus.Services.Configuration;

/// <summary>
/// Auto-configures the singleton <c>LlmConfiguration</c> row based on what
/// models are actually installed on the configured LLM servers. Does NOT
/// override user choices: it validates that configured models exist,
/// detects embedding dimension for the configured embedding model, syncs
/// discovered models to <c>LlmServerModelConfig</c>, and emits warnings
/// when configured models aren't installed yet.
/// </summary>
public interface ILlmModelAutoConfigurator
{
    /// <summary>
    /// Run auto-configuration. <paramref name="forceUpdate"/> re-detects the
    /// embedding dimension even when one is already persisted; otherwise the
    /// detection runs only when <c>EmbeddingDimension == 0</c>.
    /// </summary>
    Task<AutoConfigResult> AutoConfigureAsync(bool forceUpdate = false, CancellationToken ct = default);
}
