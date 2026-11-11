using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Learning outcomes from adaptive learning sessions
/// </summary>
public class LearningOutcomeDto
{
    [Key]
    public int Id { get; set; }

    public string OutcomeId { get; set; } = "";

    /// <summary>
    /// Type of outcome (success, failure, partial_success, error, improvement, degradation)
    /// </summary>
    public string OutcomeType { get; set; } = "";

    /// <summary>
    /// Outcome category (performance, quality, user_experience, system_reliability)
    /// </summary>
    public string Category { get; set; } = "";

    /// <summary>
    /// Detailed description of the outcome
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// Quantitative measure of the outcome (0.0 - 1.0)
    /// </summary>
    public decimal OutcomeScore { get; set; }

    /// <summary>
    /// Impact level (low, medium, high, critical)
    /// </summary>
    public string ImpactLevel { get; set; } = "";

    /// <summary>
    /// Confidence in this outcome (0.0 - 1.0)
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Whether this outcome was expected
    /// </summary>
    public bool WasExpected { get; set; }

    /// <summary>
    /// Contributing factors that led to this outcome
    /// </summary>
    public List<string> ContributingFactors { get; set; } = new();

    /// <summary>
    /// Metrics before the change
    /// </summary>
    public Dictionary<string, decimal> BeforeMetrics { get; set; } = new();

    /// <summary>
    /// Metrics after the change
    /// </summary>
    public Dictionary<string, decimal> AfterMetrics { get; set; } = new();

    /// <summary>
    /// Improvement deltas (positive = improvement, negative = degradation)
    /// </summary>
    public Dictionary<string, decimal> ImprovementDeltas { get; set; } = new();

    /// <summary>
    /// Actions recommended based on this outcome
    /// </summary>
    public List<string> RecommendedActions { get; set; } = new();

    /// <summary>
    /// Lessons learned from this outcome
    /// </summary>
    public List<string> LessonsLearned { get; set; } = new();

    /// <summary>
    /// Related outcome IDs
    /// </summary>
    public List<string> RelatedOutcomes { get; set; } = new();

    /// <summary>
    /// Duration of the outcome measurement period
    /// </summary>
    public long MeasurementPeriodMs { get; set; }

    /// <summary>
    /// When this outcome was observed
    /// </summary>
    public DateTime ObservedAt { get; set; }

    /// <summary>
    /// When this outcome was recorded
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}