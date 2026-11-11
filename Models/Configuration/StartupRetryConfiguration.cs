namespace SailNexus.Models.Configuration;

/// <summary>
/// Retry policy for Python scraper service initialization
/// (<c>_init_vector_service</c>, <c>_init_llm_transport</c>).
/// Controls how many times the scraper retries reaching external
/// dependencies (Qdrant, local LLM) at boot before giving up and
/// letting Docker Compose restart the container.
///
/// Consumed by the Python side as
/// <c>config.schema.StartupRetryConfigSchema</c>. Ships over the
/// bootstrap wire as <c>startupRetry</c>.
/// </summary>
public class StartupRetryConfiguration
{
    public int Id { get; set; }

    /// <summary>Number of boot-time retry attempts before exiting. Default: 3.</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Fixed delay in seconds between attempts. Default: 2.0s.</summary>
    public double RetryDelaySeconds { get; set; } = 2.0;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
