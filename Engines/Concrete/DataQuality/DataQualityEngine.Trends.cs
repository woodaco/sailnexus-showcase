using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text.Json;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Concrete;

public partial class DataQualityEngine
{

    public QualityBenchmarkResult AnalyzeQualityTrends(
        List<BoatListing> currentListings,
        List<BoatListing> previousListings,
        DateTime startDate,
        DateTime endDate,
        int daysPeriod)
    {
        try
        {
            var result = new QualityBenchmarkResult
            {
                AnalysisPeriodStart = startDate,
                AnalysisPeriodEnd = endDate,
                TotalListingsAnalyzed = currentListings.Count,
                QualityBySource = new Dictionary<string, double>(),
                TopQualityIssues = new List<string>(),
                DimensionTrends = new Dictionary<string, double>()
            };

            // Calculate quality metrics from actual data
            var qualityScores = new List<double>();
            var sourceScores = new Dictionary<string, List<double>>();
            var issueTypeCounts = new Dictionary<string, int>();
            var dimensionScores = new Dictionary<string, List<double>>
            {
                ["Completeness"] = new List<double>(),
                ["Accuracy"] = new List<double>(),
                ["Consistency"] = new List<double>(),
                ["Timeliness"] = new List<double>(),
                ["Reliability"] = new List<double>()
            };

            foreach (var listing in currentListings)
            {
                var scoreBreakdown = CalculateDetailedQualityScore(listing);
                qualityScores.Add(scoreBreakdown.OverallScore);

                // Track dimension scores
                dimensionScores["Completeness"].Add(scoreBreakdown.CompletenessScore);
                dimensionScores["Accuracy"].Add(scoreBreakdown.AccuracyScore);
                dimensionScores["Consistency"].Add(scoreBreakdown.ConsistencyScore);
                dimensionScores["Timeliness"].Add(scoreBreakdown.TimelinessScore);
                dimensionScores["Reliability"].Add(scoreBreakdown.ReliabilityScore);

                // Track by source
                var source = listing.Source ?? "unknown";
                if (!sourceScores.ContainsKey(source))
                    sourceScores[source] = new List<double>();
                sourceScores[source].Add(scoreBreakdown.OverallScore);

                // Track issues
                var issues = IdentifyQualityIssues(listing);
                foreach (var issue in issues)
                {
                    if (issueTypeCounts.ContainsKey(issue.IssueType))
                        issueTypeCounts[issue.IssueType]++;
                    else
                        issueTypeCounts[issue.IssueType] = 1;
                }
            }

            // Calculate aggregate scores
            result.AverageQualityScore = qualityScores.Any() ? qualityScores.Average() : 0;
            result.QualityBySource = sourceScores.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Average()
            );
            result.TopQualityIssues = issueTypeCounts
                .OrderByDescending(kvp => kvp.Value)
                .Take(5)
                .Select(kvp => kvp.Key)
                .ToList();

            // Calculate previous period scores
            var previousScores = new List<double>();
            var previousDimensionScores = new Dictionary<string, List<double>>
            {
                ["Completeness"] = new List<double>(),
                ["Accuracy"] = new List<double>(),
                ["Consistency"] = new List<double>(),
                ["Timeliness"] = new List<double>(),
                ["Reliability"] = new List<double>()
            };

            foreach (var listing in previousListings)
            {
                var scoreBreakdown = CalculateDetailedQualityScore(listing);
                previousScores.Add(scoreBreakdown.OverallScore);
                previousDimensionScores["Completeness"].Add(scoreBreakdown.CompletenessScore);
                previousDimensionScores["Accuracy"].Add(scoreBreakdown.AccuracyScore);
                previousDimensionScores["Consistency"].Add(scoreBreakdown.ConsistencyScore);
                previousDimensionScores["Timeliness"].Add(scoreBreakdown.TimelinessScore);
                previousDimensionScores["Reliability"].Add(scoreBreakdown.ReliabilityScore);
            }

            // Calculate quality trend
            var previousAverage = previousScores.Any() ? previousScores.Average() : result.AverageQualityScore;
            result.QualityTrend = result.AverageQualityScore - previousAverage;

            // Calculate dimension trends
            foreach (var dimension in dimensionScores.Keys)
            {
                var currentAvg = dimensionScores[dimension].Any() ? dimensionScores[dimension].Average() : 0;
                var previousAvg = previousDimensionScores[dimension].Any() ? previousDimensionScores[dimension].Average() : currentAvg;
                result.DimensionTrends[dimension] = currentAvg - previousAvg;
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing quality trends for {DaysPeriod} days", daysPeriod);
            throw;
        }
    }

    /// <summary>
    /// Validate data integrity for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    public ValidationSummary ValidateListingDataIntegrity(BoatListing listing)
    {
        try
        {
            var summary = new ValidationSummary();
            var issues = new List<ValidationIssue>();
            var fieldValidation = new Dictionary<string, bool>();
            var validationDetails = new Dictionary<string, string>();

            // Validate critical fields
            ValidateTitle(listing.Title, issues, fieldValidation, validationDetails);
            ValidatePrice(listing.Price, issues, fieldValidation, validationDetails);
            ValidateYear(listing.Year, issues, fieldValidation, validationDetails);

            summary.Issues = issues;
            summary.FieldValidation = fieldValidation;
            summary.ValidationDetails = validationDetails;
            summary.IsValid = issues.Count(i => i.Severity == DataQualityAlertSeverity.Critical.ToString() || i.Severity == DataQualityAlertSeverity.High.ToString()) == 0;
            summary.ValidationScore = CalculateValidationScore(fieldValidation, issues);

            return summary;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating data integrity for listing {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Calculate detailed quality score for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
}
