namespace SailNexus.DTOs.Scrapers;

public class TestResults
{
    public int TotalItems { get; set; }
    public int SuccessfulItems { get; set; }
    public int FailedItems { get; set; }
    public double AverageExtractTime { get; set; }
    public Dictionary<string, int> FieldSuccessRates { get; set; } = new();
    public List<ExtractedSample> SampleData { get; set; } = new();
    public string? ErrorMessage { get; set; }
}