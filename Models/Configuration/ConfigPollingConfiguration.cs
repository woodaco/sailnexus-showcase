namespace SailNexus.Models.Configuration;

/// <summary>
/// HTTP-timeout setting for the Python scraper's background config-polling
/// service (the fallback path when webhook-based config-change notifications
/// haven't fired). Lives as a singleton row.
///
/// Consumed by the Python side as
/// <c>config.schema.ConfigPollingConfigSchema</c>. Ships over the bootstrap
/// wire as <c>configPolling</c>.
/// </summary>
public class ConfigPollingConfiguration
{
    public int Id { get; set; }

    /// <summary>Per-request HTTP timeout in seconds. Default: 5.0s.</summary>
    public double HttpTimeoutSeconds { get; set; } = 5.0;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
