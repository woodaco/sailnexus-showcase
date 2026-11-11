namespace SailNexus.DTOs.Analytics;

public class DataQualityComparisonDto
{
    public List<ScraperQualityComparisonDto> Scrapers { get; set; } = new();
    public QualityBenchmarkDto Benchmarks { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
    public int DaysAnalyzed { get; set; }
}