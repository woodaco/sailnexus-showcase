namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Listing data-quality aggregates for the admin quality dashboard. All
/// counts and rates are computed from the live BoatListings table by the
/// data-quality engine; <see cref="Issues"/> only contains categories with
/// at least one affected record.
/// </summary>
public class DataQualityAnalyticsDto
{
    public int TotalRecords { get; set; }
    public int ValidRecords { get; set; }
    public int IncompleteRecords { get; set; }
    public int DuplicateRecords { get; set; }
    public double OverallScore { get; set; }
    public double DataCompleteness { get; set; }
    public double DataAccuracy { get; set; }
    public double DataConsistency { get; set; }
    public List<DataQualityIssueSummary> Issues { get; set; } = new();
}
