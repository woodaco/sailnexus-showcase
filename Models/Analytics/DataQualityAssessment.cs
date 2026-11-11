namespace SailNexus.Models.Analytics;

/// <summary>
/// Data quality assessment snapshot for a boat listing. Stores an overall
/// score plus a JSON breakdown of sub-scores produced by the quality engine.
/// </summary>
public class DataQualityAssessment
{
    public int Id { get; set; }
    public int ListingId { get; set; }

    /// <summary>Overall quality score, 0-100.</summary>
    public decimal OverallScore { get; set; }

    /// <summary>JSON breakdown of sub-scores and contributing signals.</summary>
    public string Breakdown { get; set; } = "{}";

    /// <summary>Version of the quality engine that produced this assessment.</summary>
    public string EngineVersion { get; set; } = "1.0";

    public DateTime AssessedAt { get; set; }

    public SailNexus.Models.Listings.BoatListing? Listing { get; set; }
}
