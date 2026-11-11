using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Body of POST /api/marketmap/recluster. Every field is forwarded to the
/// Python clustering API end-to-end — none are silently dropped. This is the
/// fix for D1 from the audit: the algorithm selector and weight sliders in
/// the admin advanced drawer actually take effect.
/// </summary>
public sealed class ReclusterRequest
{
    [Required]
    public ClusteringAlgorithmDto Algorithm { get; set; } = ClusteringAlgorithmDto.SemanticHybrid;

    [Range(2, 200)]
    public int MinClusterSize { get; set; } = 3;

    [Range(2, 500)]
    public int MaxClusters { get; set; } = 50;

    [Range(0.0, 1.0)]
    public double SimilarityThreshold { get; set; } = 0.75;

    /// <summary>
    /// Weight on semantic-embedding features. Must sum with MarketWeight to ~1.0
    /// for sensible scaling (the Python preflight enforces this).
    /// </summary>
    [Range(0.0, 1.0)]
    public double SemanticWeight { get; set; } = 0.7;

    [Range(0.0, 1.0)]
    public double MarketWeight { get; set; } = 0.3;

    public bool EnableOutlierDetection { get; set; } = true;

    /// <summary>
    /// Deterministic seed threaded into KMeans/DBSCAN/Hierarchical and the
    /// semantic-hybrid tie-breaker. Same seed + same inputs ⇒ byte-equal
    /// cluster assignments.
    /// </summary>
    public int RandomSeed { get; set; } = 42;

    /// <summary>
    /// Maximum boats to feed to the clustering run. The default of 0 means
    /// "all active listings".
    /// </summary>
    [Range(0, 100_000)]
    public int MaxListings { get; set; } = 0;
}
