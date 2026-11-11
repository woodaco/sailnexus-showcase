namespace SailNexus.DTOs.Semantic;

public class LearningAdditionalParametersDto
{
    public bool EnableDeepLearning { get; set; }

    public bool EnablePatternRecognition { get; set; }

    public bool EnableAnomalyDetection { get; set; }

    /// <summary>
    /// Minimum confidence threshold
    /// </summary>
    public decimal MinConfidenceThreshold { get; set; } = 0.7m;

    /// <summary>
    /// Maximum learning iterations
    /// </summary>
    public int MaxLearningIterations { get; set; } = 100;

    /// <summary>
    /// Learning batch size
    /// </summary>
    public int BatchSize { get; set; } = 32;

    public int DataRetentionDays { get; set; } = 30;

    public string ModelUpdateFrequency { get; set; } = "daily";

    public decimal ValidationSplitRatio { get; set; } = 0.2m;

    public int? CrossValidationFolds { get; set; }

    public string? FeatureSelectionMethod { get; set; }

    public List<string> OptimizationMetrics { get; set; } = new();

    public List<string> ExcludedFeatures { get; set; } = new();

    public LearningWeightsDto CustomWeights { get; set; } = new();
}

public class LearningWeightsDto
{
    public decimal AccuracyWeight { get; set; } = 1.0m;
    public decimal SpeedWeight { get; set; } = 1.0m;
    public decimal ResourceWeight { get; set; } = 1.0m;
    public decimal CostWeight { get; set; } = 1.0m;
}