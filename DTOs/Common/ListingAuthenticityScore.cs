using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class ListingAuthenticityScore
{
    [JsonPropertyName("authenticityScore")]
    [Range(0, 100)]
    public int AuthenticityScore { get; set; }

    public string OverallAssessment { get; set; } = "";

    public List<SimpleRedFlag> RedFlags { get; set; } = new();

    public Dictionary<string, ComponentScore> AuthenticityBreakdown { get; set; } = new();

    public string RiskLevel { get; set; } = "";

    public List<SimpleRecommendation> Recommendations { get; set; } = new();

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// True when the result is a fallback/estimate because the LLM analysis failed.
    /// Callers and UI should treat these values as unreliable.
    /// </summary>
    public bool IsEstimated { get; set; }

    public List<FraudIndicatorDetail> FraudIndicators { get; set; } = new();

    public VerificationResults VerificationResults { get; set; } = new();

    [JsonPropertyName("marketContextAnalysis")]
    public MarketContextAnalysis MarketContext { get; set; } = new();
}