namespace SailNexus.DTOs.Scrapers;

public class QualityRules
{
    public List<ValidationRule> FieldValidation { get; set; } = new();
    public List<string> RequiredFields { get; set; } = new();
    public int MinItemsPerPage { get; set; } = 1;
    public int MaxItemsPerPage { get; set; } = 200;
    public double MinConfidenceScore { get; set; } = 0.7;
    public List<string> DeduplicationFields { get; set; } = new();
    public Dictionary<string, object> CustomRules { get; set; } = new();
}