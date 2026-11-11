namespace SailNexus.DTOs.Scrapers;

public class FieldTestResult
{
    public string FieldName { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double SuccessRate { get; set; }
    public List<string> SampleValues { get; set; } = new();
    public List<string> FailureReasons { get; set; } = new();
    public string RecommendedFix { get; set; } = string.Empty;
}