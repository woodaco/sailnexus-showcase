namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Details of a failed import
/// </summary>
public class FailedImportDto
{
    public string ConfigurationName { get; set; } = "";
    public string Error { get; set; } = "";
}