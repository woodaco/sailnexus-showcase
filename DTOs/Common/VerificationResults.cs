using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class VerificationResults
{
    public List<CompletedVerification> CompletedVerifications { get; set; } = new();

    public List<PendingVerification> PendingVerifications { get; set; } = new();

    public List<FailedVerification> FailedVerifications { get; set; } = new();

    [JsonPropertyName("overallVerificationScore")]
    [Range(0, 100)]
    public int OverallVerificationScore { get; set; }
}