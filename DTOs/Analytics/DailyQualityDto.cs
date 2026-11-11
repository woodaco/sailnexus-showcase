namespace SailNexus.DTOs.Analytics;

public class DailyQualityDto
{
    public DateTime Date { get; set; }
    public int QualityScore { get; set; }
    public int RecordsProcessed { get; set; }
    public int RecordsWithIssues { get; set; }
    public double CompletenessScore { get; set; }
    public double AccuracyScore { get; set; }
    public double ConsistencyScore { get; set; }
    public int IssueCount { get; set; }
}