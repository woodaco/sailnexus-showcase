using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request model for importing scraper configurations from JSON
/// </summary>
public class ScraperConfigurationImportRequest
{
    [Required]
    public IEnumerable<ScraperConfigurationExportDto> Configurations { get; set; } = new List<ScraperConfigurationExportDto>();

    public bool OverwriteExisting { get; set; } = false;
}