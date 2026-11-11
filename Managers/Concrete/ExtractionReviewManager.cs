using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Extraction;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for extraction review moderation operations.
/// Follows IDesign pattern - controllers call managers, managers call repositories/services.
/// </summary>
public class ExtractionReviewManager : IExtractionReviewManager
{
    private readonly IExtractionReviewReader _reviewReader;
    private readonly IExtractionReviewWriter _reviewWriter;
    private readonly IExtractionReviewModerator _reviewModerator;
    private readonly IExtractionReviewBulkModerator _reviewBulkModerator;
    private readonly IExtractionReviewStatsService _reviewStats;
    private readonly IDomReplayCaptureService _domReplayService;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ExtractionReviewManager> _logger;

    public ExtractionReviewManager(
        IExtractionReviewReader reviewReader,
        IExtractionReviewWriter reviewWriter,
        IExtractionReviewModerator reviewModerator,
        IExtractionReviewBulkModerator reviewBulkModerator,
        IExtractionReviewStatsService reviewStats,
        IDomReplayCaptureService domReplayService,
        SailboatNexusContext context,
        ILogger<ExtractionReviewManager> logger)
    {
        _reviewReader = reviewReader;
        _reviewWriter = reviewWriter;
        _reviewModerator = reviewModerator;
        _reviewBulkModerator = reviewBulkModerator;
        _reviewStats = reviewStats;
        _domReplayService = domReplayService;
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PagedResult<ExtractionReviewListItemDto>> GetPendingReviewsAsync(ExtractionReviewFilterRequest filter)
    {
        return await _reviewReader.GetPendingReviewsAsync(filter);
    }

    /// <inheritdoc />
    public async Task<PagedResult<ExtractionReviewListItemDto>> GetReviewsAsync(ExtractionReviewFilterRequest filter)
    {
        return await _reviewReader.GetReviewsAsync(filter);
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto?> GetReviewByIdAsync(int id)
    {
        var review = await _reviewReader.GetReviewByIdAsync(id);

        if (review != null)
        {
            // Include DOM replay if available
            review.DomReplayCapture = await _domReplayService.GetByCaptureIdAsync(review.ExtractionCaptureId);
        }

        return review;
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto?> GetReviewByCaptureIdAsync(int captureId)
    {
        var review = await _reviewReader.GetReviewByCaptureIdAsync(captureId);

        if (review != null)
        {
            review.DomReplayCapture = await _domReplayService.GetByCaptureIdAsync(captureId);
        }

        return review;
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto> ApproveAsync(int id, int userId, ApproveExtractionRequest request, CancellationToken cancellationToken = default)
    {
        return await _reviewModerator.ApproveAsync(id, userId, request);
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto> RejectAsync(int id, int userId, RejectExtractionRequest request, CancellationToken cancellationToken = default)
    {
        return await _reviewModerator.RejectAsync(id, userId, request);
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto> EditFieldsAsync(int id, int userId, EditExtractionRequest request)
    {
        return await _reviewModerator.EditFieldsAsync(id, userId, request);
    }

    /// <inheritdoc />
    public async Task<int> BulkApproveAsync(List<int> reviewIds, int userId, string? notes, bool promoteToFixtures = false)
    {
        return await _reviewBulkModerator.BulkApproveAsync(reviewIds, userId, notes, promoteToFixtures);
    }

    /// <inheritdoc />
    public async Task<int> BulkRejectAsync(List<int> reviewIds, int userId, string notes)
    {
        return await _reviewBulkModerator.BulkRejectAsync(reviewIds, userId, notes);
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate, CancellationToken cancellationToken = default)
    {
        return await _reviewStats.GetStatsAsync(fromDate);
    }

    /// <inheritdoc />
    public async Task<LearnedRulesResponse> GetLearnedRulesForDomainAsync(string domain, CancellationToken cancellationToken = default)
    {
        // Decode URL-encoded domain
        domain = Uri.UnescapeDataString(domain);

        // Get active rules for this domain
        var rules = await _context.ExtractionRules
            .Where(r => r.Domain == domain && r.IsActive && (r.ExpiresAt == null || r.ExpiresAt > DateTime.UtcNow))
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.Confidence)
            .ToListAsync(cancellationToken);

        var response = new LearnedRulesResponse
        {
            Domain = domain,
            RulesCount = rules.Count,
            AvoidSelectors = rules
                .Where(r => r.RuleType == "AVOID_SELECTOR")
                .Select(r => new AvoidSelectorRule
                {
                    FieldName = r.FieldName,
                    Selector = r.Selector ?? "",
                    Reason = r.Reason ?? "",
                    Confidence = r.Confidence
                }).ToList(),
            ValidationRules = rules
                .Where(r => r.RuleType == "VALIDATION_REQUIRED")
                .Select(r => new LearnedValidationRule
                {
                    FieldName = r.FieldName,
                    ConfigJson = r.RuleConfigJson,
                    Reason = r.Reason ?? ""
                }).ToList(),
            ParsingRules = rules
                .Where(r => r.RuleType == "PARSING_ADJUSTMENT" || r.RuleType == "CURRENCY_CHECK")
                .Select(r => new ParsingRule
                {
                    FieldName = r.FieldName,
                    RuleType = r.RuleType,
                    ConfigJson = r.RuleConfigJson,
                    Reason = r.Reason ?? ""
                }).ToList(),
            FallbackRules = rules
                .Where(r => r.RuleType == "FALLBACK_REQUIRED")
                .Select(r => new FallbackRule
                {
                    FieldName = r.FieldName,
                    ConfigJson = r.RuleConfigJson,
                    Reason = r.Reason ?? ""
                }).ToList(),
            LastUpdated = rules.Any() ? rules.Max(r => r.UpdatedAt) : null
        };

        _logger.LogDebug("Returning {RuleCount} learned rules for domain {Domain}", rules.Count, domain);
        return response;
    }

    /// <inheritdoc />
    public async Task<ExtractionReviewDto?> ProcessAutoApprovalAsync(
        int extractionCaptureId,
        double qualityScore,
        string qualityLevel,
        string? flaggedFieldsJson)
    {
        return await _reviewWriter.ProcessAutoApprovalAsync(
            extractionCaptureId,
            qualityScore,
            qualityLevel,
            flaggedFieldsJson);
    }

    /// <inheritdoc />
    public async Task<DomReplayCaptureDto?> GetDomReplayCaptureAsync(int captureId)
    {
        return await _domReplayService.GetByCaptureIdAsync(captureId);
    }

    /// <inheritdoc />
    public async Task<int?> GetCurrentUserIdAsync(string? aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
            return null;

        // Look up the application User entity by AspNetUserId
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, cancellationToken);

        return user?.Id;
    }
}
