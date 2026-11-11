using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Download lifecycle for GGUF model files — catalog + custom URL imports
/// + cancellation. Narrow slice of the former IModelFileManager god-interface
/// (T-0688 wave-0). Progress reported via SignalR through
/// <see cref="IManagedLlmBroadcaster"/>.
/// </summary>
public interface IModelFileDownloader
{
    /// <summary>
    /// Create a LlmModelFile row from a catalog slug (if not already present)
    /// and begin downloading. Returns the row.
    /// </summary>
    Task<LlmModelFile> DownloadFromCatalogAsync(string slug, CancellationToken ct = default);

    /// <summary>
    /// Create a LlmModelFile row from a freeform URL and begin downloading.
    /// </summary>
    Task<LlmModelFile> DownloadFromUrlAsync(CustomModelImportRequest request, CancellationToken ct = default);

    Task CancelDownloadAsync(int modelFileId);
}

public record CustomModelImportRequest(
    string DisplayName,
    string SourceUrl,
    string FileName,
    string Architecture,
    string Quantization,
    LlmModelType SupportedCapabilities,
    string License,
    int? RecommendedContextSize,
    string? Sha256);
