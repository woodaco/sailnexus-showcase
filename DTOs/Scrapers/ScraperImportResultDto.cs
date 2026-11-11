namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of scraper configuration import operation
/// </summary>
public class ScraperImportResultDto
{
    public int TotalConfigurations { get; set; }
    public int SuccessfulImports { get; set; }
    public List<FailedImportDto> FailedImports { get; set; } = new List<FailedImportDto>();
    public List<string> ImportedConfigurations { get; set; } = new();
    public List<string> UpdatedConfigurations { get; set; } = new();
    public List<ImportErrorDto> SkippedConfigurations { get; set; } = new();

    public bool HasFailures => FailedImports.Any();
    public int FailedCount => FailedImports.Count;
}