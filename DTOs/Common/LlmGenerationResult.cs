namespace SailNexus.DTOs.Common;

/// <summary>
/// Result of an LLM text generation request.
/// Distinguishes between successful generation, empty response, and failure.
/// </summary>
public class LlmGenerationResult
{
    /// <summary>
    /// Whether the generation completed successfully.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// The generated text. Empty string on failure.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Error message when Success is false, null on success.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    public static LlmGenerationResult Ok(string text) => new()
    {
        Success = true,
        Text = text
    };

    /// <summary>
    /// Creates a failure result.
    /// </summary>
    public static LlmGenerationResult Fail(string error) => new()
    {
        Success = false,
        Text = string.Empty,
        Error = error
    };

    /// <summary>
    /// Creates a result for when the service is not ready.
    /// </summary>
    public static LlmGenerationResult ServiceNotReady() => new()
    {
        Success = false,
        Text = string.Empty,
        Error = "LLM service not ready"
    };
}
