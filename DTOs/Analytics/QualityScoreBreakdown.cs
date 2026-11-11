namespace SailNexus.DTOs.Analytics;

public class QualityScoreBreakdown
{
    public double OverallScore { get; set; }
    public string QualityGrade { get; set; } = "";
    public Dictionary<string, double> DimensionScores { get; set; } = new();
    public Dictionary<string, double> FieldScores { get; set; } = new();
    public List<QualityFactor> PositiveFactors { get; set; } = new();
    public List<QualityFactor> NegativeFactors { get; set; } = new();
    public double CompletenessScore { get; set; }
    public double AccuracyScore { get; set; }
    public double ConsistencyScore { get; set; }
    public double TimelinessScore { get; set; }
    public double ReliabilityScore { get; set; }
    public Dictionary<string, object> ScoreMetadata { get; set; } = new();
}

public class QualityFactor
{
    public string Factor { get; set; } = "";
    public double Impact { get; set; }
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
}