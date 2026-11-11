using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Analytics;

public class PerformanceTrendsRequest
{
    [Required]
    public List<int> ScraperConfigurationIds { get; set; } = new();

    [Range(1, 365)]
    public int Days { get; set; } = 30;
}