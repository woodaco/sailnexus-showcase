namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Disk-side maintenance: scan for orphans, reconcile stuck Downloading
/// rows. Narrow slice of the former IModelFileManager god-interface
/// (T-0688 wave-0). Invoked by the managed-LLM auto-start hosted service.
/// </summary>
public interface IModelFileMaintenance
{
    /// <summary>Scan the models directory for orphan files and surface them.</summary>
    Task<int> RefreshFromDiskAsync(CancellationToken ct = default);

    /// <summary>
    /// On startup, flip any rows stuck in Downloading/Queued that already
    /// have the complete file on disk to Complete. Mitigates the dotnet-
    /// watch race where a hot-reload killed the SHA verify step mid-flight
    /// leaving Status=Downloading despite complete bytes.
    /// </summary>
    Task ReconcileDownloadingStateAsync(CancellationToken ct = default);
}
