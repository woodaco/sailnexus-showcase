using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

public class BatchGenerateRequest
{
    [Required]
    [MinLength(1)]
    public List<string> Urls { get; set; } = new List<string>();

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string BaseScraperName { get; set; } = string.Empty;
}