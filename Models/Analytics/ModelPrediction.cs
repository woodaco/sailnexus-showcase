namespace SailNexus.Models.Analytics;

/// <summary>
/// Output of an ML/statistical prediction model. Covers price, days-on-market,
/// deal-quality, and any future prediction kinds via the PredictionKind
/// discriminator string.
/// </summary>
public class ModelPrediction
{
    public long Id { get; set; }
    public int? ListingId { get; set; }

    /// <summary>'price', 'days_on_market', 'deal_quality', etc.</summary>
    public string PredictionKind { get; set; } = "price";

    public decimal PredictedValue { get; set; }
    public decimal? ConfidenceLower { get; set; }
    public decimal? ConfidenceUpper { get; set; }

    /// <summary>Model-reported confidence, 0-1.</summary>
    public decimal ConfidenceScore { get; set; }

    public string ModelVersion { get; set; } = "v1";

    /// <summary>JSON snapshot of the feature vector used to generate this prediction.</summary>
    public string FeaturesJson { get; set; } = "{}";

    public DateTime PredictedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    public SailNexus.Models.Listings.BoatListing? Listing { get; set; }
}
