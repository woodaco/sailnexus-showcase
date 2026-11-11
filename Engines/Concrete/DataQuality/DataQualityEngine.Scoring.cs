using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text.Json;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Concrete;

public partial class DataQualityEngine
{

    public QualityScoreBreakdown CalculateDetailedQualityScore(BoatListing listing)
    {
        try
        {
            var breakdown = new QualityScoreBreakdown();

            // Calculate dimension scores
            breakdown.CompletenessScore = CalculateCompletenessScore(listing);
            breakdown.AccuracyScore = CalculateAccuracyScore(listing);
            breakdown.ConsistencyScore = CalculateConsistencyScore(listing);
            breakdown.TimelinessScore = CalculateTimelinessScore(listing);
            breakdown.ReliabilityScore = CalculateReliabilityScore(listing);

            // Calculate overall score (weighted average)
            breakdown.OverallScore =
                (breakdown.CompletenessScore * DimensionWeightCompleteness) +
                (breakdown.AccuracyScore * DimensionWeightAccuracy) +
                (breakdown.ConsistencyScore * DimensionWeightConsistency) +
                (breakdown.TimelinessScore * DimensionWeightTimeliness) +
                (breakdown.ReliabilityScore * DimensionWeightReliability);

            // Determine quality grade
            breakdown.QualityGrade = DetermineQualityGrade(breakdown.OverallScore);

            // Set dimension scores dictionary
            breakdown.DimensionScores = new Dictionary<string, double>
            {
                { "Completeness", breakdown.CompletenessScore },
                { "Accuracy", breakdown.AccuracyScore },
                { "Consistency", breakdown.ConsistencyScore },
                { "Timeliness", breakdown.TimelinessScore },
                { "Reliability", breakdown.ReliabilityScore }
            };

            return breakdown;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating detailed quality score for listing {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Identify quality issues for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    public List<DtoDataQualityIssue> IdentifyQualityIssues(BoatListing listing)
    {
        try
        {
            var issues = new List<DtoDataQualityIssue>();

            // Check for missing required fields
            if (string.IsNullOrWhiteSpace(listing.Title))
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_TITLE",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.Critical),
                    Field = "Title",
                    Description = "Listing title is missing",
                    RecommendedAction = "Add a descriptive title",
                    Impact = ImpactMissingTitle,
                    AutoResolvable = false
                });
            }

            if (listing.Price <= 0)
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_PRICE",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.Critical),
                    Field = "Price",
                    Description = "Listing price is missing or invalid",
                    RecommendedAction = "Add a valid price",
                    Impact = ImpactMissingPrice,
                    AutoResolvable = false
                });
            }

            // Important fields
            if (!listing.Year.HasValue || listing.Year <= 0)
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_YEAR",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.High),
                    Field = "Year",
                    Description = "Listing year is missing",
                    RecommendedAction = "Add the manufacture year",
                    Impact = WeightYear,
                    AutoResolvable = false
                });
            }

            if (string.IsNullOrWhiteSpace(listing.Make))
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_MAKE",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.High),
                    Field = "Make",
                    Description = "Listing make/manufacturer is missing",
                    RecommendedAction = "Add the boat manufacturer",
                    Impact = WeightMake,
                    AutoResolvable = false
                });
            }

            if (string.IsNullOrWhiteSpace(listing.Model))
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_MODEL",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.High),
                    Field = "Model",
                    Description = "Listing model is missing",
                    RecommendedAction = "Add the boat model",
                    Impact = WeightModel,
                    AutoResolvable = false
                });
            }

            if ((listing.LengthOverall ?? 0) <= 0)
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_LENGTH",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.High),
                    Field = "Length",
                    Description = "Listing length is missing",
                    RecommendedAction = "Add the boat length overall",
                    Impact = WeightLength,
                    AutoResolvable = false
                });
            }

            // Desirable fields
            if (listing.Images == null || listing.Images.Count == 0)
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_IMAGES",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.Medium),
                    Field = "Images",
                    Description = "Listing has no images",
                    RecommendedAction = "Add photos of the boat",
                    Impact = WeightImages,
                    AutoResolvable = false
                });
            }

            if (string.IsNullOrWhiteSpace(listing.Description))
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_DESCRIPTION",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.Medium),
                    Field = "Description",
                    Description = "Listing description is missing",
                    RecommendedAction = "Add a detailed description of the boat",
                    Impact = WeightDescription,
                    AutoResolvable = false
                });
            }

            if (string.IsNullOrWhiteSpace(listing.City) && string.IsNullOrWhiteSpace(listing.State))
            {
                issues.Add(new DtoDataQualityIssue
                {
                    IssueId = "MISSING_LOCATION",
                    IssueType = "Missing Data",
                    Severity = nameof(DataQualityAlertSeverity.Medium),
                    Field = "Location",
                    Description = "Listing location is missing",
                    RecommendedAction = "Add the city and/or state where the boat is located",
                    Impact = WeightLocation,
                    AutoResolvable = false
                });
            }

            return issues.OrderByDescending(i => i.Impact).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error identifying quality issues for listing {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Check compliance standards for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
}
