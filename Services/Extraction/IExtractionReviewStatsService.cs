using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Stats / dashboard counts for the extraction-review moderation surface.
/// </summary>
public interface IExtractionReviewStatsService
{
    Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate = null);
}
