using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Extraction;

public sealed class ExtractionReviewReader : IExtractionReviewReader
{
    private readonly IExtractionReviewRepository _reviewRepo;
    private readonly IPromotedFixtureRepository _promotedFixtureRepo;
    private readonly ILogger<ExtractionReviewReader> _logger;

    public ExtractionReviewReader(
        IExtractionReviewRepository reviewRepo,
        IPromotedFixtureRepository promotedFixtureRepo,
        ILogger<ExtractionReviewReader> logger)
    {
        _reviewRepo = reviewRepo ?? throw new ArgumentNullException(nameof(reviewRepo));
        _promotedFixtureRepo = promotedFixtureRepo ?? throw new ArgumentNullException(nameof(promotedFixtureRepo));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PagedResult<ExtractionReviewListItemDto>> GetPendingReviewsAsync(ExtractionReviewFilterRequest filter)
    {
        filter.Status = ReviewStatus.Pending;
        return await GetReviewsAsync(filter);
    }

    public async Task<PagedResult<ExtractionReviewListItemDto>> GetReviewsAsync(ExtractionReviewFilterRequest filter)
    {
        var (items, totalCount) = await _reviewRepo.GetFilteredAsync(
            status: filter.Status,
            qualityLevel: filter.QualityLevel,
            domain: filter.Domain,
            fromDate: filter.FromDate,
            toDate: filter.ToDate,
            page: filter.Page,
            pageSize: filter.PageSize,
            sortBy: filter.SortBy,
            sortDescending: filter.SortDescending);

        var dtoItems = items.Select(r => new ExtractionReviewListItemDto
        {
            Id = r.Id,
            ExtractionCaptureId = r.ExtractionCaptureId,
            SourceUrl = r.ExtractionCapture?.SourceUrl ?? "",
            Domain = r.ExtractionCapture?.Domain ?? "",
            Status = r.Status,
            AutoApproved = r.AutoApproved,
            QualityScore = r.QualityScore,
            QualityLevel = r.QualityLevel,
            FieldsEditedCount = r.FieldsEditedCount,
            CreatedAt = r.CreatedAt,
            ReviewedAt = r.ReviewedAt,
            ReviewedByUserName = r.ReviewedByUser?.DisplayName,
            HasVisualCapture = r.ExtractionCapture?.HasVisualCapture ?? false,
            BoatListingId = r.BoatListingId
        }).ToList();

        // Populate HasPromotedFixture / PromotedFixtureId for this page in one
        // batched query so the moderation UI can badge promoted rows without
        // N+1 calls.
        var listingIds = dtoItems
            .Where(d => d.BoatListingId.HasValue)
            .Select(d => d.BoatListingId!.Value)
            .Distinct()
            .ToList();
        if (listingIds.Count > 0)
        {
            var promoted = await _promotedFixtureRepo.GetActiveByListingIdsAsync(listingIds);
            var byListing = promoted
                .Where(p => p.BoatListingId.HasValue)
                .GroupBy(p => p.BoatListingId!.Value)
                .ToDictionary(g => g.Key, g => g.Max(p => p.Id));

            foreach (var dto in dtoItems)
            {
                if (dto.BoatListingId.HasValue && byListing.TryGetValue(dto.BoatListingId.Value, out var id))
                {
                    dto.HasPromotedFixture = true;
                    dto.PromotedFixtureId = id;
                }
            }
        }

        return PagedResult<ExtractionReviewListItemDto>.Create(
            dtoItems,
            totalCount,
            filter.Page,
            filter.PageSize);
    }

    public async Task<ExtractionReviewDto?> GetReviewByIdAsync(int id)
    {
        var review = await _reviewRepo.GetByIdAsync(id);
        if (review == null) return null;
        var dto = ExtractionReviewMapping.MapToDto(review, _logger);
        await HydratePromotedFixtureAsync(dto);
        return dto;
    }

    public async Task<ExtractionReviewDto?> GetReviewByCaptureIdAsync(int captureId)
    {
        var review = await _reviewRepo.GetByCaptureIdAsync(captureId);
        if (review == null) return null;
        var dto = ExtractionReviewMapping.MapToDto(review, _logger);
        await HydratePromotedFixtureAsync(dto);
        return dto;
    }

    /// <summary>
    /// Populate <see cref="ExtractionReviewDto.HasPromotedFixture"/> and
    /// <see cref="ExtractionReviewDto.PromotedFixtureId"/> for a single DTO.
    /// No-op when the review has no associated listing.
    /// </summary>
    private async Task HydratePromotedFixtureAsync(ExtractionReviewDto dto)
    {
        if (dto.BoatListingId is not int listingId) return;
        var promoted = await _promotedFixtureRepo.GetActiveByListingIdAsync(listingId);
        if (promoted != null)
        {
            dto.HasPromotedFixture = true;
            dto.PromotedFixtureId = promoted.Id;
        }
    }
}
