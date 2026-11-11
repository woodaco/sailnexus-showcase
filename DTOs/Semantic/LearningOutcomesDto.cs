namespace SailNexus.DTOs.Semantic;

public class LearningOutcomesDto
{
    /// <summary>
    /// Success rate of learning
    /// </summary>
    public decimal SuccessRate { get; set; }

    /// <summary>
    /// Performance improvement achieved
    /// </summary>
    public decimal PerformanceImprovement { get; set; }

    /// <summary>
    /// Number of patterns discovered
    /// </summary>
    public int PatternsDiscovered { get; set; }

    /// <summary>
    /// Number of rules created
    /// </summary>
    public int RulesCreated { get; set; }

    /// <summary>
    /// Number of rules updated
    /// </summary>
    public int RulesUpdated { get; set; }

    /// <summary>
    /// Number of anomalies detected
    /// </summary>
    public int AnomaliesDetected { get; set; }

    /// <summary>
    /// Key insights discovered
    /// </summary>
    public List<string> KeyInsights { get; set; } = new();

    /// <summary>
    /// Patterns identified
    /// </summary>
    public List<PatternDto> Patterns { get; set; } = new();

    public List<ImprovementDto> Improvements { get; set; } = new();

    public List<string> ErrorsCorrected { get; set; } = new();

    public List<string> RecommendationsGenerated { get; set; } = new();
}

/// <summary>
/// DTO for patterns
/// </summary>
public class PatternDto
{
    public string PatternType { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Confidence { get; set; }
    public int Occurrences { get; set; }
}

/// <summary>
/// DTO for improvements
/// </summary>
public class ImprovementDto
{
    public string Area { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal ImprovementPercentage { get; set; }
    public string Status { get; set; } = "";
}