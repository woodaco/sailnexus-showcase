namespace SailNexus.Models.Configuration;

/// <summary>
/// A GGUF model file available to managed llama-server instances. Either
/// downloaded from the curated catalog, imported from a custom URL, or
/// discovered on disk. One model file can back many managed instances.
/// </summary>
public class LlmModelFile
{
    public int Id { get; set; }

    /// <summary>Human-friendly display name (e.g., "Qwen3 9B (Q4_K_M)").</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>On-disk filename (e.g., "qwen3-9b-q4_k_m.gguf").</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Absolute path inside the backend's model volume (e.g., "/models/qwen3-9b-q4_k_m.gguf").</summary>
    public string LocalPath { get; set; } = string.Empty;

    /// <summary>Source URL (HuggingFace raw URL or similar).</summary>
    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>Expected SHA256; when set, verified on download completion.</summary>
    public string? Sha256 { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>Model architecture (e.g., "qwen3", "llama", "nomic-embed", "bge").</summary>
    public string Architecture { get; set; } = string.Empty;

    /// <summary>Quantization tag (e.g., "Q4_K_M", "Q8_0", "F16").</summary>
    public string Quantization { get; set; } = string.Empty;

    /// <summary>Suggested --ctx-size for instances serving this model.</summary>
    public int? RecommendedContextSize { get; set; }

    /// <summary>Output vector dimension for Embedding-capable models. Null
    /// for non-embedding models and for embedding models we haven't detected
    /// yet. Drives Qdrant collection sizing — a 768-dim and a 384-dim model
    /// cannot share a collection.</summary>
    public int? EmbeddingDimension { get; set; }

    /// <summary>Capability flags the model supports (TextGeneration | Embedding | Vision | ToolCalling).</summary>
    public LlmModelType SupportedCapabilities { get; set; } = LlmModelType.TextGeneration;

    public string License { get; set; } = string.Empty;

    /// <summary>Catalog slug when sourced from the curated catalog; null for custom imports.</summary>
    public string? CatalogSlug { get; set; }

    /// <summary>Where this file came from. Selects the download strategy
    /// (direct HTTPS vs Ollama manifest-resolve) and auth header lookup.</summary>
    public ModelSource Source { get; set; } = ModelSource.CustomUrl;

    /// <summary>Source-scheme reference. For <see cref="ModelSource.Ollama"/>
    /// this is the ``library/model:tag`` string the operator typed. For
    /// <see cref="ModelSource.Quantized"/> this is ``from:{sourceId}:{type}``.
    /// Null for HuggingFace direct URLs / local-disk imports.</summary>
    public string? SourceRef { get; set; }

    public ModelDownloadStatus Status { get; set; } = ModelDownloadStatus.NotStarted;

    public double ProgressPercent { get; set; }

    public long BytesDownloaded { get; set; }

    public string? DownloadError { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<ManagedLlmInstance> Instances { get; set; } = new List<ManagedLlmInstance>();
}

public enum ModelDownloadStatus
{
    NotStarted = 0,
    Downloading = 1,
    Complete = 2,
    Failed = 3,
    Deleted = 4,
    // Waiting on the ModelFileManager download semaphore. Appears when a
    // seeder kicks off multiple downloads on first boot or when an admin
    // queues a second download while one is already streaming.
    Queued = 5,
}

public enum ModelSource
{
    // HuggingFace direct URL (the majority of the curated catalog).
    HuggingFace = 0,
    // Ollama registry (``library/model:tag``). Model manifest is resolved
    // to a GGUF blob digest before the normal download pipeline runs.
    Ollama = 1,
    // Freeform HTTPS URL the operator pasted.
    CustomUrl = 2,
    // Output of an on-demand quantization job (llama-quantize container).
    Quantized = 3,
    // Pre-existing file discovered on disk via RefreshFromDisk.
    Local = 4,
}
