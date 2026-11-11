using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Exceptions;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;
using ComplianceResult = SailNexus.DTOs.Analytics.ComplianceResult;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager implementation for data quality operations following IDesign methodology.
/// Orchestrates repository access and engine processing for quality assessments.
/// Manager handles I/O, Engine handles pure business logic.
/// Listing-scoped methods throw <see cref="ListingNotFoundException"/> when the
/// target listing does not exist; the global exception middleware maps that to 404.
/// </summary>
public class DataQualityManager : IDataQualityManager
{
    // Quality score band thresholds (0-100 scale).
    private const int HighQualityScoreThreshold = 80;
    private const int MediumQualityScoreThreshold = 60;
    // Lookback for the candidate pool used when finding similar listings.
    private const int SimilarListingLookbackYears = 5;

    private readonly IListingRepository _listingRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IDataQualityEngine _dataQualityEngine;
    private readonly IAnalyticsCache _cacheService;
    private readonly IAnalyticsCacheInvalidator _cacheInvalidator;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<DataQualityManager> _logger;

    public DataQualityManager(
        IListingRepository listingRepository,
        IAdminRepository adminRepository,
        IDataQualityEngine dataQualityEngine,
        IAnalyticsCache cacheService,
        IAnalyticsCacheInvalidator cacheInvalidator,
        SailboatNexusContext context,
        ILogger<DataQualityManager> logger)
    {
        _listingRepository = listingRepository;
        _adminRepository = adminRepository;
        _dataQualityEngine = dataQualityEngine;
        _cacheService = cacheService;
        _cacheInvalidator = cacheInvalidator;
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<DataQualityMetric> AssessListingQualityAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        var result = _dataQualityEngine.AssessListingQuality(listing);
        await _cacheInvalidator.InvalidateQualityAsync();
        return result;
    }

    /// <inheritdoc/>
    public async Task<QualityScoreBreakdown> GetQualityScoreBreakdownAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        return _dataQualityEngine.CalculateDetailedQualityScore(listing);
    }

    /// <inheritdoc/>
    public async Task<ValidationSummary> ValidateListingIntegrityAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        return _dataQualityEngine.ValidateListingDataIntegrity(listing);
    }

    /// <inheritdoc/>
    public async Task<List<DtoDataQualityIssue>> GetQualityIssuesAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        return _dataQualityEngine.IdentifyQualityIssues(listing);
    }

    /// <inheritdoc/>
    public async Task<PagedResult<DtoDataQualityIssue>> GetQualityIssuesPagedAsync(
        int listingId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;

        // Existence check throws if the listing is missing (mapped to 404).
        await GetListingOrThrowAsync(listingId);

        // W7-9: paging pushed down to SQL. We page over the persisted
        // DataQualityIssues table — the same table the audit/cleanup jobs
        // write to — so the controller never pulls the full result set into
        // memory just to slice it.
        var baseQuery = _context.DataQualityIssues
            .AsNoTracking()
            .Where(i => i.ListingId == listingId);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var rows = await baseQuery
            .OrderByDescending(i => i.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i => new DtoDataQualityIssue
            {
                IssueId = i.Id.ToString(),
                IssueType = i.IssueType,
                Severity = i.Status,
                Description = i.Description,
                RecommendedAction = i.SuggestedFix ?? string.Empty,
                DetectedAt = i.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        return PagedResult<DtoDataQualityIssue>.Create(rows, totalCount, page, pageSize);
    }

    /// <inheritdoc/>
    public async Task<QualityImprovementSuggestions> GetImprovementSuggestionsAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        return _dataQualityEngine.GenerateImprovementSuggestions(listing);
    }

    /// <inheritdoc/>
    public async Task<ComplianceResult> CheckComplianceAsync(int listingId)
    {
        var listing = await GetListingOrThrowAsync(listingId);
        return _dataQualityEngine.CheckComplianceStandards(listing);
    }

    /// <inheritdoc/>
    public async Task<SimilarListingsResponse> FindSimilarListingsAsync(int listingId, double threshold, int maxResults)
    {
        var listing = await GetListingOrThrowAsync(listingId);

        // Manager handles I/O: fetch candidate listings
        var candidates = await _adminRepository.GetListingsForPeriodAsync(
            DateTime.UtcNow.AddYears(-SimilarListingLookbackYears),
            DateTime.UtcNow,
            null);

        // Engine handles pure business logic
        var similarListings = _dataQualityEngine.FindSimilarListings(listing, candidates, threshold);
        var limitedResults = similarListings.Take(maxResults).ToList();

        return new SimilarListingsResponse
        {
            ReferenceListing = MapToListingSummary(listing),
            SimilarListings = limitedResults.Select(MapToListingSummary).ToList(),
            SimilarityThreshold = threshold,
            TotalFound = similarListings.Count,
            ResultsReturned = limitedResults.Count
        };
    }

    /// <inheritdoc/>
    public async Task<BatchQualityAssessmentResponse> AssessBatchAsync(List<int> listingIds)
    {
        var listings = new List<BoatListing>();
        var notFoundIds = new List<int>();

        foreach (var id in listingIds)
        {
            var listing = await _listingRepository.GetByIdAsync(id);
            if (listing != null)
            {
                listings.Add(listing);
            }
            else
            {
                notFoundIds.Add(id);
            }
        }

        var assessments = _dataQualityEngine.AssessListingQualityBatch(listings);

        return new BatchQualityAssessmentResponse
        {
            Assessments = assessments,
            ProcessedCount = listings.Count,
            NotFoundIds = notFoundIds,
            Summary = new QualityBatchSummary
            {
                AverageQualityScore = assessments.Count > 0 ? (double)assessments.Average(a => a.QualityScore) : 0,
                HighQualityCount = assessments.Count(a => a.QualityScore >= HighQualityScoreThreshold),
                MediumQualityCount = assessments.Count(a => a.QualityScore >= MediumQualityScoreThreshold && a.QualityScore < HighQualityScoreThreshold),
                LowQualityCount = assessments.Count(a => a.QualityScore < MediumQualityScoreThreshold),
                IssuesFound = assessments.Count(a => !string.IsNullOrEmpty(a.Issues))
            }
        };
    }

    /// <inheritdoc/>
    public async Task<DataQualityMetricsDto> GenerateQualityReportAsync(DateTime startDate, DateTime endDate, string? sourceFilter = null)
    {
        // Manager handles I/O: fetch listings for current and previous periods
        var listings = await _adminRepository.GetListingsForPeriodAsync(startDate, endDate, sourceFilter);

        var previousPeriodStart = startDate.AddDays(-(endDate - startDate).Days);
        var previousListings = await _adminRepository.GetListingsForPeriodAsync(previousPeriodStart, startDate, sourceFilter);

        // Engine handles pure business logic
        return _dataQualityEngine.GenerateQualityReport(listings, previousListings, startDate, endDate);
    }

    /// <inheritdoc/>
    public async Task<QualityBenchmarkResult> AnalyzeTrendsAsync(int days)
    {
        var endDate = DateTime.UtcNow;
        var startDate = endDate.AddDays(-days);
        var previousStartDate = startDate.AddDays(-days);

        // Manager handles I/O: fetch listings for current and previous periods
        var currentListings = await _adminRepository.GetListingsForPeriodAsync(startDate, endDate, null);
        var previousListings = await _adminRepository.GetListingsForPeriodAsync(previousStartDate, startDate, null);

        // Engine handles pure business logic
        return _dataQualityEngine.AnalyzeQualityTrends(currentListings, previousListings, startDate, endDate, days);
    }

    /// <inheritdoc/>
    public async Task<BasicQualityStatistics> GetBasicStatisticsAsync(CancellationToken cancellationToken = default)
    {
        return await _cacheService.GetOrSetAsync(
            "dataquality:stats",
            async () =>
            {
                var duplicateCount = await _listingRepository.GetQueryable()
                    .GroupBy(l => new { l.Title, l.Price, l.Make, l.Model })
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Count() - 1)
                    .SumAsync(c => c, cancellationToken);

                var missingPriceCount = await _listingRepository.CountAsync(l => l.Price <= 0, cancellationToken);
                var missingImagesCount = await _listingRepository.CountAsync(l => !l.Images.Any(), cancellationToken);
                var missingDescriptionCount = await _listingRepository.CountAsync(l => string.IsNullOrWhiteSpace(l.Description), cancellationToken);
                var missingLocationCount = await _listingRepository.CountAsync(l => string.IsNullOrWhiteSpace(l.City) && string.IsNullOrWhiteSpace(l.State), cancellationToken);

                return new BasicQualityStatistics
                {
                    DuplicateListingsCount = duplicateCount,
                    MissingPriceCount = missingPriceCount,
                    MissingImagesCount = missingImagesCount,
                    MissingDescriptionCount = missingDescriptionCount,
                    MissingLocationCount = missingLocationCount,
                    GeneratedAt = DateTime.UtcNow
                };
            },
            AnalyticsCachePolicy.DataQualityReport);
    }

    /// <inheritdoc/>
    public async Task<bool> ListingExistsAsync(int listingId)
    {
        var listing = await _listingRepository.GetByIdAsync(listingId);
        return listing != null;
    }

    /// <summary>
    /// Loads a listing by id, throwing <see cref="ListingNotFoundException"/> if it is missing.
    /// The global exception middleware maps that to HTTP 404.
    /// </summary>
    private async Task<BoatListing> GetListingOrThrowAsync(int listingId)
    {
        return await _listingRepository.GetByIdAsync(listingId)
            ?? throw new ListingNotFoundException(listingId);
    }

    /// <summary>
    /// Maps a BoatListing to a ListingSummary DTO.
    /// </summary>
    private static ListingSummary MapToListingSummary(BoatListing listing)
    {
        return new ListingSummary
        {
            Id = listing.Id,
            Title = listing.Title ?? "",
            Price = listing.Price,
            Year = listing.Year,
            Make = listing.Make ?? "",
            Model = listing.Model ?? ""
        };
    }
}
