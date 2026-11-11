using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Complete learning results data from analysis
/// </summary>
public class LearningResultDataDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Analysis identifier that generated these results
    /// </summary>
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Overall learning score (0.0 - 1.0)
    /// </summary>
    public decimal OverallLearningScore { get; set; }

    /// <summary>
    /// Model performance before learning
    /// </summary>
    public decimal ModelPerformanceBefore { get; set; }

    /// <summary>
    /// Model performance after learning
    /// </summary>
    public decimal ModelPerformanceAfter { get; set; }

    /// <summary>
    /// Knowledge gained score (0.0 - 1.0)
    /// </summary>
    public decimal KnowledgeGainedScore { get; set; }

    /// <summary>
    /// Skill improvement score (0.0 - 1.0)
    /// </summary>
    public decimal SkillImprovementScore { get; set; }

    /// <summary>
    /// Adaptation effectiveness score (0.0 - 1.0)
    /// </summary>
    public decimal AdaptationEffectivenessScore { get; set; }

    /// <summary>
    /// Learning stability score (0.0 - 1.0)
    /// </summary>
    public decimal LearningStabilityScore { get; set; }

    /// <summary>
    /// Generalization capability score (0.0 - 1.0)
    /// </summary>
    public decimal GeneralizationScore { get; set; }

    /// <summary>
    /// Convergence rate score (0.0 - 1.0)
    /// </summary>
    public decimal ConvergenceRateScore { get; set; }

    /// <summary>
    /// Learning efficiency score (0.0 - 1.0)
    /// </summary>
    public decimal LearningEfficiencyScore { get; set; }

    /// <summary>
    /// Retention score for learned knowledge (0.0 - 1.0)
    /// </summary>
    public decimal RetentionScore { get; set; }

    /// <summary>
    /// Transfer learning score (0.0 - 1.0)
    /// </summary>
    public decimal TransferLearningScore { get; set; }

    /// <summary>
    /// Robustness score (0.0 - 1.0)
    /// </summary>
    public decimal RobustnessScore { get; set; }

    /// <summary>
    /// Key learning insights discovered
    /// </summary>
    public List<string> KeyInsights { get; set; } = new();

    /// <summary>
    /// Patterns discovered during learning
    /// </summary>
    public List<string> DiscoveredPatterns { get; set; } = new();

    /// <summary>
    /// Rules learned or modified
    /// </summary>
    public List<string> LearnedRules { get; set; } = new();

    /// <summary>
    /// Strategies developed or improved
    /// </summary>
    public List<string> ImprovedStrategies { get; set; } = new();

    public List<string> IdentifiedKnowledgeGaps { get; set; } = new();

    /// <summary>
    /// Areas where learning was most effective
    /// </summary>
    public List<string> MostEffectiveAreas { get; set; } = new();

    /// <summary>
    /// Areas where learning was least effective
    /// </summary>
    public List<string> LeastEffectiveAreas { get; set; } = new();

    /// <summary>
    /// Future learning opportunities identified
    /// </summary>
    public List<string> FutureLearningOpportunities { get; set; } = new();

    /// <summary>
    /// Learning objectives achieved
    /// </summary>
    public List<string> AchievedObjectives { get; set; } = new();

    /// <summary>
    /// Learning objectives not achieved
    /// </summary>
    public List<string> UnachievedObjectives { get; set; } = new();

    /// <summary>
    /// Statistical measures from learning process
    /// </summary>
    public Dictionary<string, decimal> StatisticalMeasures { get; set; } = new();

    /// <summary>
    /// Feature importance scores
    /// </summary>
    public Dictionary<string, decimal> FeatureImportance { get; set; } = new();

    public Dictionary<string, List<decimal>> LearningCurves { get; set; } = new();

    /// <summary>
    /// Model parameters before learning
    /// </summary>
    public Dictionary<string, object> ModelParametersBefore { get; set; } = new();

    /// <summary>
    /// Model parameters after learning
    /// </summary>
    public Dictionary<string, object> ModelParametersAfter { get; set; } = new();

    public Dictionary<string, decimal> ValidationResults { get; set; } = new();

    public Dictionary<string, decimal> CrossValidationScores { get; set; } = new();

    public Dictionary<string, decimal> TestSetPerformance { get; set; } = new();

    /// <summary>
    /// Comparison with baseline models
    /// </summary>
    public Dictionary<string, decimal> BaselineComparisons { get; set; } = new();

    /// <summary>
    /// When this learning analysis was performed
    /// </summary>
    public DateTime AnalysisPerformedAt { get; set; }

    public long LearningDurationMs { get; set; }

    /// <summary>
    /// When these results were recorded
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}