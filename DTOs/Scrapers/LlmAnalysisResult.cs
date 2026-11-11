namespace SailNexus.DTOs.Scrapers;

public class LlmAnalysisResult
{
    public bool Success { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public WebsiteStructureAnalysis Structure { get; set; } = new();
    public ExtractionSchema ExtractedSchema { get; set; } = new();
    public List<string> DetectedPatterns { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public double ConfidenceScore { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;
}