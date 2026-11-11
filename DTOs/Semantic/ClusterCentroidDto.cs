using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Centroid features for a semantic cluster
/// </summary>
public class ClusterCentroidDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Cluster identifier this centroid belongs to
    /// </summary>
    public string ClusterId { get; set; } = "";

    /// <summary>
    /// Dimensionality of the feature vector
    /// </summary>
    public int Dimensions { get; set; }

    /// <summary>
    /// Feature vector representing the cluster center
    /// </summary>
    public List<decimal> FeatureVector { get; set; } = new();

    /// <summary>
    /// Named features with their values
    /// </summary>
    public Dictionary<string, decimal> NamedFeatures { get; set; } = new();

    /// <summary>
    /// Normalized feature values (0.0 - 1.0)
    /// </summary>
    public Dictionary<string, decimal> NormalizedFeatures { get; set; } = new();

    /// <summary>
    /// Feature importance scores
    /// </summary>
    public Dictionary<string, decimal> FeatureImportance { get; set; } = new();

    /// <summary>
    /// Statistical measures of the centroid
    /// </summary>
    public Dictionary<string, decimal> StatisticalMeasures { get; set; } = new();

    /// <summary>
    /// Distance metrics to other clusters
    /// </summary>
    public Dictionary<string, decimal> InterClusterDistances { get; set; } = new();

    /// <summary>
    /// Variance within the cluster for each feature
    /// </summary>
    public Dictionary<string, decimal> IntraClusterVariance { get; set; } = new();

    /// <summary>
    /// Standard deviation within the cluster for each feature
    /// </summary>
    public Dictionary<string, decimal> IntraClusterStdDev { get; set; } = new();

    /// <summary>
    /// Range (min-max) for each feature within the cluster
    /// </summary>
    public Dictionary<string, List<decimal>> FeatureRanges { get; set; } = new();

    /// <summary>
    /// Confidence scores for each feature
    /// </summary>
    public Dictionary<string, decimal> FeatureConfidence { get; set; } = new();

    /// <summary>
    /// Feature stability scores over time
    /// </summary>
    public Dictionary<string, decimal> FeatureStability { get; set; } = new();

    /// <summary>
    /// Quality metrics for the centroid
    /// </summary>
    public Dictionary<string, decimal> QualityMetrics { get; set; } = new();

    /// <summary>
    /// Algorithm used to compute the centroid
    /// </summary>
    public string Algorithm { get; set; } = "";

    public Dictionary<string, object> AlgorithmParameters { get; set; } = new();

    /// <summary>
    /// When this centroid was computed
    /// </summary>
    public DateTime ComputedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// How many iterations were used to compute the centroid
    /// </summary>
    public int ComputationIterations { get; set; }

    /// <summary>
    /// Convergence score achieved during computation
    /// </summary>
    public decimal ConvergenceScore { get; set; }

    /// <summary>
    /// Whether the centroid computation converged
    /// </summary>
    public bool Converged { get; set; }
}