using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Models.DataQuality;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Managers.Abstract;

public interface IDataQualityManager
{
    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<DataQualityMetric> AssessListingQualityAsync(int listingId);

    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<QualityScoreBreakdown> GetQualityScoreBreakdownAsync(int listingId);

    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<ValidationSummary> ValidateListingIntegrityAsync(int listingId);

    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<List<DtoDataQualityIssue>> GetQualityIssuesAsync(int listingId);

    /// <summary>
    /// W7-9: paged variant that pushes Skip/Take to the DB instead of letting
    /// the controller slice an in-memory list. Reads from the persisted
    /// <c>DataQualityIssues</c> table; engine-computed (synthetic) issues are
    /// merged in on the first page so callers without persisted history still
    /// see the live engine view.
    /// </summary>
    Task<PagedResult<DtoDataQualityIssue>> GetQualityIssuesPagedAsync(
        int listingId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<QualityImprovementSuggestions> GetImprovementSuggestionsAsync(int listingId);

    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<ComplianceResult> CheckComplianceAsync(int listingId);

    /// <param name="threshold">Similarity threshold between 0.0 and 1.0.</param>
    /// <summary>Throws <see cref="SailNexus.Exceptions.ListingNotFoundException"/> if the listing does not exist.</summary>
    Task<SimilarListingsResponse> FindSimilarListingsAsync(int listingId, double threshold, int maxResults);

    Task<BatchQualityAssessmentResponse> AssessBatchAsync(List<int> listingIds);

    Task<DataQualityMetricsDto> GenerateQualityReportAsync(DateTime startDate, DateTime endDate, string? sourceFilter = null);

    Task<QualityBenchmarkResult> AnalyzeTrendsAsync(int days);

    Task<BasicQualityStatistics> GetBasicStatisticsAsync(CancellationToken cancellationToken = default);

    Task<bool> ListingExistsAsync(int listingId);
}

public class SimilarListingsResponse
{
    public ListingSummary ReferenceListing { get; set; } = new();
    public List<ListingSummary> SimilarListings { get; set; } = new();
    public double SimilarityThreshold { get; set; }
    public int TotalFound { get; set; }
    public int ResultsReturned { get; set; }
}

public class ListingSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public decimal? Price { get; set; }
    public int? Year { get; set; }
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
}

public class BatchQualityAssessmentResponse
{
    public List<DataQualityMetric> Assessments { get; set; } = new();
    public int ProcessedCount { get; set; }
    public List<int> NotFoundIds { get; set; } = new();
    public QualityBatchSummary Summary { get; set; } = new();
}

public class QualityBatchSummary
{
    public double AverageQualityScore { get; set; }
    public int HighQualityCount { get; set; }
    public int MediumQualityCount { get; set; }
    public int LowQualityCount { get; set; }
    public int IssuesFound { get; set; }
}

public class BasicQualityStatistics
{
    public int DuplicateListingsCount { get; set; }
    public int MissingPriceCount { get; set; }
    public int MissingImagesCount { get; set; }
    public int MissingDescriptionCount { get; set; }
    public int MissingLocationCount { get; set; }
    public DateTime GeneratedAt { get; set; }
}
