using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

public class BulkScraperOperationRequest
{
    public IEnumerable<int> ScraperConfigurationIds { get; set; } = new List<int>();

    [Required]
    public BulkScraperOperation Operation { get; set; }
}