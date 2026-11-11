namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for cluster centroid features
/// </summary>
public class CentroidFeaturesDto
{
    /// <summary>
    /// Average price in the cluster
    /// </summary>
    public decimal? AveragePrice { get; set; }

    /// <summary>
    /// Average boat length in feet
    /// </summary>
    public decimal? AverageLength { get; set; }

    /// <summary>
    /// Average year of boats in cluster
    /// </summary>
    public int? AverageYear { get; set; }

    /// <summary>
    /// Most common boat type in cluster
    /// </summary>
    public string? DominantBoatType { get; set; }

    /// <summary>
    /// Most common location
    /// </summary>
    public string? DominantLocation { get; set; }

    public int? AverageEngineHours { get; set; }

    /// <summary>
    /// Percentage of boats with diesel engines
    /// </summary>
    public decimal? DieselPercentage { get; set; }

    /// <summary>
    /// Average condition score (1-10)
    /// </summary>
    public decimal? AverageConditionScore { get; set; }

    /// <summary>
    /// Common features across cluster
    /// </summary>
    public List<string> CommonFeatures { get; set; } = new();

    /// <summary>
    /// Price variance within cluster
    /// </summary>
    public decimal? PriceVariance { get; set; }

    /// <summary>
    /// Cluster quality score
    /// </summary>
    public decimal? QualityScore { get; set; }
}