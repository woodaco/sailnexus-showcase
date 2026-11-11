namespace SailNexus.DTOs.Scrapers;

public class TemplateTestResult
{
    public string Url { get; set; } = string.Empty;
    public bool Success { get; set; }

    public bool WasSuccessful => Success;
    public int ItemsExtracted { get; set; }
    public Dictionary<string, object> SampleData { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public List<FailedField> FailedFields { get; set; } = new();
    public double ExecutionTime { get; set; }
    public DateTime TestedAt { get; set; } = DateTime.UtcNow;
    public string FieldName { get; set; } = string.Empty;
    public string Selector { get; set; } = string.Empty;
    public string ErrorMessage => Errors.FirstOrDefault() ?? string.Empty;
}