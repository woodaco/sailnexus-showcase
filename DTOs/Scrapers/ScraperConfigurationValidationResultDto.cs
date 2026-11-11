namespace SailNexus.DTOs.Scrapers;

public class ScraperConfigurationValidationResultDto
{
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public ValidationDetails Details { get; set; } = new();
    public List<ValidationError> Errors { get; set; } = new();
    public List<ValidationWarning> Warnings { get; set; } = new();
}