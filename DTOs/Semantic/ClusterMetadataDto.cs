using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Metadata for semantic clusters
/// </summary>
public class ClusterMetadataDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Cluster identifier this metadata belongs to
    /// </summary>
    public string ClusterId { get; set; } = "";

    public string ClusteringAlgorithm { get; set; } = "";

    public string AlgorithmVersion { get; set; } = "";

    public Dictionary<string, object> AlgorithmParameters { get; set; } = new();

    /// <summary>
    /// Distance metric used for clustering
    /// </summary>
    public string DistanceMetric { get; set; } = "";

    public string FeatureExtractionMethod { get; set; } = "";

    public List<string> PreprocessingSteps { get; set; } = new();

    public string? FeatureScalingMethod { get; set; }

    /// <summary>
    /// Dimensionality reduction technique used (if any)
    /// </summary>
    public string? DimensionalityReduction { get; set; }

    /// <summary>
    /// Number of dimensions after reduction
    /// </summary>
    public int? ReducedDimensions { get; set; }

    /// <summary>
    /// Original number of dimensions
    /// </summary>
    public int OriginalDimensions { get; set; }

    /// <summary>
    /// Number of data points used for clustering
    /// </summary>
    public int DataPointCount { get; set; }

    /// <summary>
    /// Total number of clusters found
    /// </summary>
    public int TotalClusters { get; set; }

    /// <summary>
    /// Optimal number of clusters (if determined)
    /// </summary>
    public int? OptimalClusterCount { get; set; }

    /// <summary>
    /// Cluster validation metrics
    /// </summary>
    public Dictionary<string, decimal> ValidationMetrics { get; set; } = new();

    /// <summary>
    /// Silhouette score for the clustering
    /// </summary>
    public decimal? SilhouetteScore { get; set; }

    public decimal? CalinskiHarabaszIndex { get; set; }

    public decimal? DaviesBouldinIndex { get; set; }

    /// <summary>
    /// Inertia (within-cluster sum of squares)
    /// </summary>
    public decimal? Inertia { get; set; }

    /// <summary>
    /// Inter-cluster distance statistics
    /// </summary>
    public Dictionary<string, decimal> InterClusterStats { get; set; } = new();

    /// <summary>
    /// Intra-cluster distance statistics
    /// </summary>
    public Dictionary<string, decimal> IntraClusterStats { get; set; } = new();

    public Dictionary<string, int> ClusterSizeDistribution { get; set; } = new();

    /// <summary>
    /// Quality assessment scores
    /// </summary>
    public Dictionary<string, decimal> QualityScores { get; set; } = new();

    /// <summary>
    /// Stability scores over different runs
    /// </summary>
    public Dictionary<string, decimal> StabilityScores { get; set; } = new();

    public Dictionary<string, object> ConvergenceInfo { get; set; } = new();

    public Dictionary<string, decimal> ComputationalResources { get; set; } = new();

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Memory usage in MB
    /// </summary>
    public decimal? MemoryUsageMB { get; set; }

    public long? CpuTimeMs { get; set; }

    /// <summary>
    /// Random seed used (for reproducibility)
    /// </summary>
    public int? RandomSeed { get; set; }

    /// <summary>
    /// Cross-validation results (if applicable)
    /// </summary>
    public Dictionary<string, decimal> CrossValidationResults { get; set; } = new();

    /// <summary>
    /// Hyperparameter tuning results (if applicable)
    /// </summary>
    public Dictionary<string, object> HyperparameterTuningResults { get; set; } = new();

    /// <summary>
    /// Feature importance scores
    /// </summary>
    public Dictionary<string, decimal> FeatureImportance { get; set; } = new();

    public Dictionary<string, decimal> DataQualityMetrics { get; set; } = new();

    /// <summary>
    /// Outliers detected and removed
    /// </summary>
    public List<string> OutliersDetected { get; set; } = new();

    /// <summary>
    /// Noise points identified
    /// </summary>
    public List<string> NoisePoints { get; set; } = new();

    /// <summary>
    /// Cluster evolution information (if tracking over time)
    /// </summary>
    public Dictionary<string, object> ClusterEvolution { get; set; } = new();

    /// <summary>
    /// Comparison with previous clustering runs
    /// </summary>
    public Dictionary<string, decimal> PreviousRunComparisons { get; set; } = new();

    /// <summary>
    /// Business interpretation of clusters
    /// </summary>
    public Dictionary<string, string> BusinessInterpretation { get; set; } = new();

    /// <summary>
    /// Actionable insights derived from clustering
    /// </summary>
    public List<string> ActionableInsights { get; set; } = new();

    /// <summary>
    /// Recommendations based on clustering results
    /// </summary>
    public List<string> Recommendations { get; set; } = new();

    /// <summary>
    /// Known limitations of this clustering
    /// </summary>
    public List<string> KnownLimitations { get; set; } = new();

    /// <summary>
    /// Future improvements suggested
    /// </summary>
    public List<string> FutureImprovements { get; set; } = new();

    /// <summary>
    /// When the clustering was performed
    /// </summary>
    public DateTime ClusteredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this metadata was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Data source information
    /// </summary>
    public Dictionary<string, string> DataSources { get; set; } = new();

    /// <summary>
    /// Environment information where clustering was performed
    /// </summary>
    public Dictionary<string, string> Environment { get; set; } = new();
}