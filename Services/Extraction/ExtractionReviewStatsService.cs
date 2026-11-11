using SailNexus.DTOs.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Extraction;

public sealed class ExtractionReviewStatsService : IExtractionReviewStatsService
{
    private readonly IExtractionReviewRepository _reviewRepo;

    public ExtractionReviewStatsService(IExtractionReviewRepository reviewRepo)
    {
        _reviewRepo = reviewRepo ?? throw new ArgumentNullException(nameof(reviewRepo));
    }

    public async Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate = null)
    {
        return await _reviewRepo.GetStatsAsync(fromDate);
    }
}
