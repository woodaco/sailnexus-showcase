namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed DTO for learning rule performance evaluation (replaces Dictionary<string, object>)
/// </summary>
public class LearningRuleEvaluation
{
    // Basic metrics
    public int RuleId { get; set; }
    public string RuleName { get; set; } = "";
    public int ScraperId { get; set; }
    public int TotalApplications { get; set; }
    public int SuccessfulApplications { get; set; }
    public double SuccessRate { get; set; }
    public string OverallGrade { get; set; } = "";
    public double OverallScore { get; set; }

    // Performance metrics
    public LearningRulePerformanceMetrics Performance { get; set; } = new();

    // Trend analysis
    public MarketTrendAnalysisDto Trends { get; set; } = new();

    // Ranking information
    public RankingInfo Ranking { get; set; } = new();

    // Improvement patterns
    public List<ImprovementPattern> ImprovementPatterns { get; set; } = new();

    // Time analysis
    public TimeAnalysis TimeAnalysis { get; set; } = new();

    // Recommendations
    public List<string> Recommendations { get; set; } = new();

    // Context information
    public EvaluationContext Context { get; set; } = new();

    // Error information (if evaluation failed)
    public string? Error { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Performance metrics for rule evaluation
/// </summary>
public class LearningRulePerformanceMetrics
{
    public double AveragePerformanceImprovement { get; set; }
    public double AverageConfidenceScore { get; set; }
    public double AverageLearningValue { get; set; }
    public double TotalImpactValue { get; set; }
    public double ImpactPerDay { get; set; }
}

// Using TrendAnalysis from IntelligenceResults.cs - removed duplicate

/// <summary>
/// Ranking information compared to other rules
/// </summary>
public class RankingInfo
{
    public int SuccessRateRank { get; set; }
    public int ImprovementRank { get; set; }
    public int TotalRulesCompared { get; set; }
}

public class ImprovementPattern
{
    public string Type { get; set; } = "";
    public int Count { get; set; }
    public double AverageImprovement { get; set; }
}

/// <summary>
/// Time-based analysis data
/// </summary>
public class TimeAnalysis
{
    public DateTime FirstApplication { get; set; }
    public DateTime LastApplication { get; set; }
    public int DaysActive { get; set; }
    public double ApplicationsPerDay { get; set; }
}

/// <summary>
/// Evaluation context and metadata
/// </summary>
public class EvaluationContext
{
    public DateTime EvaluationTimestamp { get; set; }
    public DateTime DataFreshness { get; set; }
}