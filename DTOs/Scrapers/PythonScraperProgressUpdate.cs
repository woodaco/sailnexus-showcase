namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for Python scraper progress update callbacks
/// </summary>
public class PythonScraperProgressUpdate
{
    public int RunId { get; set; }
    public Dictionary<string, object> Progress { get; set; } = new();
}