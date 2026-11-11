namespace SailNexus.DTOs.Analytics;

public class QualityBenchmarkResult
{
    public DateTime AnalysisPeriodStart { get; set; }
    public DateTime AnalysisPeriodEnd { get; set; }
    public int TotalListingsAnalyzed { get; set; }
    public double AverageQualityScore { get; set; }
    public double QualityTrend { get; set; } // Positive = improving, negative = declining
    public Dictionary<string, double> QualityBySource { get; set; } = new();
    public Dictionary<string, int> IssueFrequency { get; set; } = new();
    public List<QualityBenchmarkTrendPoint> TrendPoints { get; set; } = new();
    public QualityDistribution QualityDistribution { get; set; } = new();
    public List<string> TopQualityIssues { get; set; } = new();
    public Dictionary<string, double> DimensionTrends { get; set; } = new();
}

public class QualityBenchmarkTrendPoint
{
    public DateTime Date { get; set; }
    public double AverageScore { get; set; }
    public int ListingCount { get; set; }
}

public class QualityDistribution
{
    public int ExcellentCount { get; set; } // 90-100
    public int GoodCount { get; set; }      // 75-89
    public int FairCount { get; set; }      // 60-74
    public int PoorCount { get; set; }      // 40-59
    public int VeryPoorCount { get; set; }  // 0-39
}