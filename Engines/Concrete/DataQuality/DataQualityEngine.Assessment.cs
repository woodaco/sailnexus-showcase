using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text.Json;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Concrete;

public partial class DataQualityEngine
{

    public DataQualityMetric AssessListingQuality(BoatListing listing)
    {
        try
        {
            var qualityScore = CalculateDetailedQualityScore(listing);
            var issues = IdentifyQualityIssues(listing);
            var suggestions = GenerateImprovementSuggestions(listing);

            var metric = new DataQualityMetric
            {
                EntityType = EntityTypeBoatListing,
                EntityId = listing.Id,
                QualityScore = (decimal)qualityScore.OverallScore,
                CompletenessScore = (decimal)qualityScore.CompletenessScore,
                AccuracyScore = (decimal)qualityScore.AccuracyScore,
                ConsistencyScore = (decimal)qualityScore.ConsistencyScore,
                TimelinessScore = (decimal)qualityScore.TimelinessScore,
                LastEvaluated = DateTime.UtcNow,
                Issues = JsonSerializer.Serialize(issues.Select(i => new { i.IssueType, i.Description, i.Severity }).ToList()),
                Recommendations = JsonSerializer.Serialize(suggestions.Suggestions.Select(s => new { s.Title, s.Description, s.Priority }).ToList()),
                NextEvaluationDue = DateTime.UtcNow.AddDays(NextEvaluationDays),
                EvaluatedBy = EvaluatorSystem,
                Version = 1
            };

            return metric;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error assessing quality for listing {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Assess quality for multiple listings in batch.
    /// Pure business logic - no I/O.
    /// </summary>
    public List<DataQualityMetric> AssessListingQualityBatch(List<BoatListing> listings)
    {
        return listings.Select(AssessListingQuality).ToList();
    }

    /// <summary>
    /// Generate quality report from provided listings data.
    /// Pure business logic - Manager provides the listings and previous period listings.
    /// </summary>
    public DataQualityMetricsDto GenerateQualityReport(
        List<BoatListing> listings,
        List<BoatListing> previousPeriodListings,
        DateTime startDate,
        DateTime endDate)
    {
        try
        {
            var report = new DataQualityMetricsDto
            {
                StartDate = startDate,
                EndDate = endDate,
                TotalListings = listings.Count,
                ListingsWithIssues = 0
            };

            // Calculate actual quality metrics from listings
            var qualityScores = new List<double>();
            var sourceScores = new Dictionary<string, List<double>>();
            var issueTypeCounts = new Dictionary<string, int>();

            foreach (var listing in listings)
            {
                var scoreBreakdown = CalculateDetailedQualityScore(listing);
                qualityScores.Add(scoreBreakdown.OverallScore);

                // Track issues
                var issues = IdentifyQualityIssues(listing);
                if (issues.Any())
                {
                    report.ListingsWithIssues++;

                    foreach (var issue in issues)
                    {
                        if (issueTypeCounts.ContainsKey(issue.IssueType))
                            issueTypeCounts[issue.IssueType]++;
                        else
                            issueTypeCounts[issue.IssueType] = 1;
                    }
                }

                // Track by source
                var source = listing.Source ?? "unknown";
                if (!sourceScores.ContainsKey(source))
                    sourceScores[source] = new List<double>();
                sourceScores[source].Add(scoreBreakdown.OverallScore);
            }

            // Calculate aggregated metrics
            report.AverageQualityScore = qualityScores.Any() ? qualityScores.Average() : 0;
            report.QualityScoreBySource = sourceScores.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Average()
            );
            report.IssueTypeCount = issueTypeCounts;
            report.MostCommonIssues = issueTypeCounts
                .OrderByDescending(kvp => kvp.Value)
                .Take(5)
                .Select(kvp => kvp.Key)
                .ToList();

            // Calculate quality trend (compare with previous period)
            var previousScores = previousPeriodListings.Select(l => CalculateDetailedQualityScore(l).OverallScore).ToList();
            var previousAverage = previousScores.Any() ? previousScores.Average() : report.AverageQualityScore;
            report.QualityTrend = report.AverageQualityScore - previousAverage;

            return report;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating quality report for period {StartDate} to {EndDate}", startDate, endDate);
            throw;
        }
    }

    /// <summary>
    /// Find similar listings from provided candidates.
    /// Pure business logic - Manager provides the candidate listings.
    /// </summary>
    public List<BoatListing> FindSimilarListings(BoatListing listing, List<BoatListing> candidates, double similarityThreshold = DefaultSimilarityThreshold)
    {
        try
        {
            // Exclude the current listing from candidates
            candidates = candidates.Where(c => c.Id != listing.Id).ToList();

            // Calculate similarity scores for each candidate
            var scoredListings = new List<(BoatListing Listing, double Score)>();

            foreach (var candidate in candidates)
            {
                var score = CalculateSimilarityScore(listing, candidate);
                if (score >= similarityThreshold)
                {
                    scoredListings.Add((candidate, score));
                }
            }

            // Return top 10 listings ranked by similarity score
            return scoredListings
                .OrderByDescending(sl => sl.Score)
                .Take(MaxSimilarListings)
                .Select(sl => sl.Listing)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding similar listings for {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Analyze quality trends from provided listings for current and previous periods.
    /// Pure business logic - Manager provides the data.
    /// </summary>
}
