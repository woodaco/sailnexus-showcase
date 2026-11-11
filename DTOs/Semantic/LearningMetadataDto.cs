using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Metadata for adaptive learning processes and results
/// </summary>
public class LearningMetadataDto
{
    [Key]
    public int Id { get; set; }

    public string LearningAlgorithm { get; set; } = "";

    public string AlgorithmVersion { get; set; } = "";

    public string ModelArchitecture { get; set; } = "";

    /// <summary>
    /// Model version identifier
    /// </summary>
    public string ModelVersion { get; set; } = "";

    public List<string> TrainingDataSources { get; set; } = new();

    public List<string> PreprocessingSteps { get; set; } = new();

    public List<string> FeatureEngineeringTechniques { get; set; } = new();

    /// <summary>
    /// Learning parameters and hyperparameters
    /// </summary>
    public Dictionary<string, object> LearningParameters { get; set; } = new();

    public Dictionary<string, object> OptimizationSettings { get; set; } = new();

    /// <summary>
    /// Validation strategy employed
    /// </summary>
    public string ValidationStrategy { get; set; } = "";

    public Dictionary<string, object> CrossValidationConfig { get; set; } = new();

    /// <summary>
    /// Performance metrics tracked
    /// </summary>
    public List<string> PerformanceMetrics { get; set; } = new();

    public Dictionary<string, object> EarlyStoppingCriteria { get; set; } = new();

    public Dictionary<string, object> LearningRateSchedule { get; set; } = new();

    public List<string> RegularizationTechniques { get; set; } = new();

    public List<string> DataAugmentationStrategies { get; set; } = new();

    /// <summary>
    /// Transfer learning approach (if applicable)
    /// </summary>
    public string? TransferLearningApproach { get; set; }

    /// <summary>
    /// Pre-trained model used (if applicable)
    /// </summary>
    public string? PretrainedModel { get; set; }

    /// <summary>
    /// Hardware configuration used for learning
    /// </summary>
    public Dictionary<string, string> HardwareConfiguration { get; set; } = new();

    public Dictionary<string, string> SoftwareEnvironment { get; set; } = new();

    /// <summary>
    /// Computational resources consumed
    /// </summary>
    public Dictionary<string, decimal> ComputationalResources { get; set; } = new();

    public Dictionary<string, decimal> DatasetStatistics { get; set; } = new();

    public List<string> QualityControlMeasures { get; set; } = new();

    public Dictionary<string, string> ExperimentTracking { get; set; } = new();

    public Dictionary<string, string> VersionControl { get; set; } = new();

    public Dictionary<string, object> ReproducibilityInfo { get; set; } = new();

    /// <summary>
    /// Random seeds used for reproducibility
    /// </summary>
    public Dictionary<string, int> RandomSeeds { get; set; } = new();

    /// <summary>
    /// A/B testing configuration (if applicable)
    /// </summary>
    public Dictionary<string, object> ABTestingConfig { get; set; } = new();

    /// <summary>
    /// Learning objectives and goals
    /// </summary>
    public List<string> LearningObjectives { get; set; } = new();

    /// <summary>
    /// Success criteria for the learning process
    /// </summary>
    public List<string> SuccessCriteria { get; set; } = new();

    public List<string> ConstraintsAndLimitations { get; set; } = new();

    /// <summary>
    /// Assumptions made during learning
    /// </summary>
    public List<string> Assumptions { get; set; } = new();

    /// <summary>
    /// Risk factors identified
    /// </summary>
    public List<string> RiskFactors { get; set; } = new();

    /// <summary>
    /// Mitigation strategies for identified risks
    /// </summary>
    public Dictionary<string, string> RiskMitigations { get; set; } = new();

    public List<string> EthicalConsiderations { get; set; } = new();

    public List<string> PrivacyAndSecurityMeasures { get; set; } = new();

    /// <summary>
    /// Compliance requirements met
    /// </summary>
    public List<string> ComplianceRequirements { get; set; } = new();

    public List<string> DocumentationReferences { get; set; } = new();

    /// <summary>
    /// Related research papers and sources
    /// </summary>
    public List<string> ResearchReferences { get; set; } = new();

    /// <summary>
    /// Team members involved
    /// </summary>
    public List<string> TeamMembers { get; set; } = new();

    /// <summary>
    /// Review and approval history
    /// </summary>
    public List<string> ReviewHistory { get; set; } = new();

    /// <summary>
    /// When this learning process was initiated
    /// </summary>
    public DateTime LearningInitiatedAt { get; set; }

    /// <summary>
    /// When this learning process was completed
    /// </summary>
    public DateTime? LearningCompletedAt { get; set; }

    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this metadata was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}