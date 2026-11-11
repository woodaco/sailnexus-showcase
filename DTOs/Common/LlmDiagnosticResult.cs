namespace SailNexus.DTOs.Common;

/// <summary>
/// Diagnostic information from the LLM service
/// </summary>
public class LlmDiagnosticResult
{
    /// <summary>
    /// Whether the LLM service is healthy
    /// </summary>
    public bool IsHealthy { get; set; }

    public long ResponseTimeMs { get; set; }

    /// <summary>
    /// Last successful query timestamp
    /// </summary>
    public DateTime? LastSuccessfulQuery { get; set; }

    /// <summary>
    /// Error message if unhealthy
    /// </summary>
    public string? ErrorMessage { get; set; }
}
