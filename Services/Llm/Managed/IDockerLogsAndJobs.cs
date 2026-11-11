namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Streaming log capture, one-shot quantization jobs, and volume uploads.
/// Narrow slice of the former IDockerRuntime god-interface (T-0688 wave-0).
/// </summary>
public interface IDockerLogsAndJobs
{
    IAsyncEnumerable<LogEntry> StreamLogsAsync(string containerId, CancellationToken ct = default);

    /// <summary>
    /// Run a one-shot job container to completion. Used for quantization —
    /// spawns ``llama-quantize``, streams stdout/stderr to ``onLogLine``,
    /// waits for exit, removes the container, returns exit code + last log
    /// lines for error reporting.
    /// </summary>
    Task<(int ExitCode, string LogTail)> RunQuantizationJobAsync(
        QuantizationJobSpec spec,
        Action<string>? onLogLine = null,
        CancellationToken ct = default);

    /// <summary>
    /// Push a local file onto a volume mounted on this engine via a busybox
    /// helper container. Used by the model-file engine sync path to seed
    /// GGUF files on remote engines. The tar stream must be plain USTAR
    /// (NOT gzipped — Docker's archive endpoint rejects gzip with a
    /// pipe-broken error).
    /// </summary>
    Task UploadFileToVolumeAsync(
        string volumeName,
        string destinationPathInVolume,
        string localFilePath,
        IProgress<(long BytesSent, long TotalBytes)>? progress = null,
        CancellationToken ct = default);
}
