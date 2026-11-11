namespace SailNexus.DTOs.Semantic;

public class AdaptationConfigurationDto
{
    /// <summary>
    /// Component name
    /// </summary>
    public string Component { get; set; } = "";

    public string Version { get; set; } = "";

    /// <summary>
    /// Enabled status
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Performance settings
    /// </summary>
    public PerformanceSettingsDto Performance { get; set; } = new();

    /// <summary>
    /// Algorithm settings
    /// </summary>
    public AlgorithmSettingsDto Algorithm { get; set; } = new();

    /// <summary>
    /// Data processing settings
    /// </summary>
    public DataProcessingSettingsDto DataProcessing { get; set; } = new();

    public List<string> FeatureFlags { get; set; } = new();
}

public class PerformanceSettingsDto
{
    public int? MaxThreads { get; set; }
    public int? BatchSize { get; set; }
    public int? TimeoutSeconds { get; set; }
    public decimal? MemoryLimitMB { get; set; }
    public bool CacheEnabled { get; set; }
}

public class AlgorithmSettingsDto
{
    public string AlgorithmType { get; set; } = "";
    public decimal? LearningRate { get; set; }
    public int? MaxIterations { get; set; }
    public decimal? ConvergenceThreshold { get; set; }
    public string OptimizationMethod { get; set; } = "";
}

public class DataProcessingSettingsDto
{
    public bool NormalizeData { get; set; }
    public bool RemoveOutliers { get; set; }
    public decimal? OutlierThreshold { get; set; }
    public string SamplingMethod { get; set; } = "";
    public decimal? SamplingRate { get; set; }
}