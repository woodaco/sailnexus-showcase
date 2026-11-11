namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Post-download lifecycle for model files: delete, quantize, push to a
/// remote engine. Narrow slice of the former IModelFileManager god-interface
/// (T-0688 wave-0).
/// </summary>
public interface IModelFileLifecycle
{
    /// <summary>
    /// Quantize a completed full-precision model file into a smaller variant.
    /// Spawns a one-shot ``llama-quantize`` container against the same
    /// ``llm-models`` volume. Returns the output row (status=Downloading
    /// while the container runs). Set <paramref name="allowRequantize"/>
    /// when the source is itself already quantized (e.g. Q5_K_M → Q4_K_M);
    /// llama-quantize errors out otherwise.
    /// </summary>
    Task<Models.Configuration.LlmModelFile> QuantizeAsync(
        int sourceModelFileId,
        string quantizationType,
        string? outputFileName = null,
        bool allowRequantize = false,
        CancellationToken ct = default);

    /// <summary>
    /// Push a completed GGUF file from the backend's local models volume
    /// onto a target engine's ``llm-models`` volume. Used when an instance
    /// is pinned to a remote engine — the local copy isn't reachable by
    /// the remote daemon, so the orchestrator requires Present status
    /// before starting the container. Creates/updates the matching
    /// ``ModelFileEnginePresences`` row. No-op when engineId matches the
    /// default engine (file already local).
    /// </summary>
    Task PushModelToEngineAsync(int modelFileId, int engineId, CancellationToken ct = default);

    /// <summary>
    /// Remove the file from disk and mark the row deleted. Fails if any
    /// managed instance still references this model file.
    /// </summary>
    Task DeleteAsync(int modelFileId, CancellationToken ct = default);
}
