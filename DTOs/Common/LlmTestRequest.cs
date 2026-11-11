using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Common;

/// <summary>
/// Request for LLM connectivity and functionality testing
/// </summary>
public class LlmTestRequest
{
    /// <summary>
    /// The prompt or query to send to the LLM
    /// </summary>
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Query { get; set; } = string.Empty;

    /// <summary>
    /// The temperature for LLM responses (0.0 - 1.0)
    /// Higher values produce more creative but less predictable responses
    /// </summary>
    [Range(0.0, 1.0)]
    public float? Temperature { get; set; } = 0.7f;
}
