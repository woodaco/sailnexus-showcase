namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Details of a failed bulk operation
/// </summary>
public class BulkOperationFailureDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public string Error { get; set; } = "";
}