using SailNexus.DTOs.Semantic;

namespace SailNexus.DTOs.Scrapers;

public class ScraperPerformanceDto
{
    public List<PerformanceDataPointDto> ResponseTimes { get; set; } = new List<PerformanceDataPointDto>();
    public List<PerformanceDataPointDto> SuccessRates { get; set; } = new List<PerformanceDataPointDto>();
}