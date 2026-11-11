using System.Collections.Concurrent;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Process-wide download/quantize bookkeeping shared across the three
/// narrow model-file services (<see cref="IModelFileDownloader"/>,
/// <see cref="IModelFileLifecycle"/>, <see cref="IModelFileMaintenance"/>).
/// Used to track active downloads for cancellation, serialize the
/// model-download queue, and serialize quantization jobs.
/// </summary>
internal static class ModelFileSharedState
{
    /// <summary>
    /// Per-model-file download cancellation tokens. Populated when a
    /// download starts; <see cref="IModelFileDownloader.CancelDownloadAsync"/>
    /// removes + cancels its entry.
    /// </summary>
    public static readonly ConcurrentDictionary<int, CancellationTokenSource> ActiveDownloads = new();

    /// <summary>
    /// Serialize model downloads. Running three 5-GB HF downloads in parallel
    /// saturates the link and starves every stream — in production Qwen3.5-9B
    /// silently stalled at 59% when the seeder kicked off three concurrent
    /// downloads. One at a time is slower on aggregate but far more reliable
    /// and gives predictable per-file ETAs.
    /// </summary>
    public static readonly SemaphoreSlim DownloadSemaphore = new(1, 1);

    /// <summary>
    /// Separate semaphore from <see cref="DownloadSemaphore"/> — quantization
    /// and download are independent resources. Sequencing prevents multiple
    /// llama-quantize containers from thrashing CPU/disk concurrently.
    /// </summary>
    public static readonly SemaphoreSlim QuantizeSemaphore = new(1, 1);
}
