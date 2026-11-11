namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Wire shape for a single insight card in the admin
/// <c>Adaptive learning › Insights</c> tab. Field set + casing mirrors
/// the frontend <c>LearningInsight</c> TS interface exactly.
/// </summary>
public sealed class LearningInsightCardDto
{
    public required string Id { get; init; }
    /// <summary>One of: pattern, anomaly, opportunity, risk.</summary>
    public required string Type { get; init; }
    /// <summary>Grouping key for the UI category sections.</summary>
    public required string Category { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public decimal Confidence { get; init; }
    /// <summary>Free-text impact descriptor (e.g. "high", "medium").</summary>
    public required string Impact { get; init; }
    public bool Actionable { get; init; }
    public List<string> Recommendations { get; init; } = new();
    public List<object> DataEvidence { get; init; } = new();
    public DateTime ValidFrom { get; init; } = DateTime.UtcNow;
    public DateTime? ValidTo { get; init; }
    public List<string> Tags { get; init; } = new();
}
