namespace SailNexus.DTOs.Scrapers;

public class ScraperConfigurationImportDto
{
    public List<ScraperConfigurationExportDto> Configurations { get; set; } = new();
}