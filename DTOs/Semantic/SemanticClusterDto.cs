namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic clusters
/// </summary>
public class SemanticClusterDto
{
    public int Id { get; set; }
    public string ClusterId { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public int Size { get; set; }
    public decimal CoherenceScore { get; set; }
    public string[] KeyThemes { get; set; } = Array.Empty<string>();
    public string? MarketCategory { get; set; }
    public decimal? AveragePriceFrom { get; set; }
    public decimal? AveragePriceTo { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Representative items from this cluster
    /// </summary>
    public List<SemanticClusterItemDto> RepresentativeItems { get; set; } = new();

    /// <summary>
    /// Centroid features (simplified for display)
    /// </summary>
    public CentroidFeaturesDto CentroidFeatures { get; set; } = new();
}

/// <summary>
/// DTO for semantic cluster items
/// </summary>
public class SemanticClusterItemDto
{
    public int Id { get; set; }
    public int? BoatListingId { get; set; }
    public string? ExternalItemId { get; set; }
    public string ItemTitle { get; set; } = "";
    public string? ItemUrl { get; set; }
    public decimal SimilarityScore { get; set; }
    public decimal? DistanceFromCentroid { get; set; }
    public bool IsRepresentative { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Simplified item content for display
    /// </summary>
    public ClusterItemContentDto ItemContent { get; set; } = new();

    /// <summary>
    /// Related boat listing information (if available)
    /// </summary>
    public BoatListingSummaryDto? BoatListing { get; set; }
}

/// <summary>
/// DTO for boat listing summary in cluster items
/// </summary>
public class BoatListingSummaryDto
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public decimal Price { get; set; }
    public decimal LengthOverall { get; set; }
    public string? MainImageUrl { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string SourceUrl { get; set; } = "";
}