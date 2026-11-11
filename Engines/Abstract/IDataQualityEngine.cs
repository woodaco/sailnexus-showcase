using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure business logic engine for data quality assessment.
/// Following IDesign methodology: Engines contain NO I/O operations.
/// All data is passed in as parameters from the Manager layer.
/// </summary>
public interface IDataQualityEngine
{
    /// <summary>
    /// Calculate duplicate listings count from provided data.
    /// Pure business logic - no I/O.
    /// </summary>
    int CalculateDuplicateListings(List<BoatListing> listings);

    /// <summary>
    /// Calculate missing price count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    int CalculateMissingPriceCount(List<BoatListing> listings);

    /// <summary>
    /// Calculate missing images count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    int CalculateMissingImagesCount(List<BoatListing> listings);

    /// <summary>
    /// Calculate missing description count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    int CalculateMissingDescriptionCount(List<BoatListing> listings);

    /// <summary>
    /// Calculate missing location count from provided listings.
    /// Pure business logic - no I/O.
    /// </summary>
    int CalculateMissingLocationCount(List<BoatListing> listings);

    /// <summary>
    /// Assess quality for a single listing.
    /// Pure business logic - no I/O.
    /// </summary>
    DataQualityMetric AssessListingQuality(BoatListing listing);

    /// <summary>
    /// Assess quality for multiple listings in batch.
    /// Pure business logic - no I/O.
    /// </summary>
    List<DataQualityMetric> AssessListingQualityBatch(List<BoatListing> listings);

    /// <summary>
    /// Generate quality report from provided listings data.
    /// Pure business logic - Manager provides the listings and previous period listings.
    /// </summary>
    DataQualityMetricsDto GenerateQualityReport(
        List<BoatListing> listings,
        List<BoatListing> previousPeriodListings,
        DateTime startDate,
        DateTime endDate);

    /// <summary>
    /// Find similar listings from provided candidates.
    /// Pure business logic - Manager provides the candidate listings.
    /// </summary>
    List<BoatListing> FindSimilarListings(BoatListing listing, List<BoatListing> candidates, double similarityThreshold = 0.85);

    /// <summary>
    /// Analyze quality trends from provided listings for current and previous periods.
    /// Pure business logic - Manager provides the data.
    /// </summary>
    QualityBenchmarkResult AnalyzeQualityTrends(
        List<BoatListing> currentListings,
        List<BoatListing> previousListings,
        DateTime startDate,
        DateTime endDate,
        int daysPeriod);

    /// <summary>
    /// Validate data integrity for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    ValidationSummary ValidateListingDataIntegrity(BoatListing listing);

    /// <summary>
    /// Calculate detailed quality score for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    QualityScoreBreakdown CalculateDetailedQualityScore(BoatListing listing);

    /// <summary>
    /// Identify quality issues for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    List<DtoDataQualityIssue> IdentifyQualityIssues(BoatListing listing);

    /// <summary>
    /// Check compliance standards for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    ComplianceResult CheckComplianceStandards(BoatListing listing);

    /// <summary>
    /// Generate improvement suggestions for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    QualityImprovementSuggestions GenerateImprovementSuggestions(BoatListing listing);
}
