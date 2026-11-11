namespace SailNexus.DTOs.Semantic;

public class LearningRecommendationParametersDto
{
    /// <summary>
    /// Target component or area
    /// </summary>
    public string Target { get; set; } = "";

    /// <summary>
    /// Action to take
    /// </summary>
    public string Action { get; set; } = "";

    /// <summary>
    /// Priority level (1-10)
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Threshold values
    /// </summary>
    public ThresholdValuesDto Thresholds { get; set; } = new();

    public ConfigurationSettingsDto Settings { get; set; } = new();

    /// <summary>
    /// Resource requirements
    /// </summary>
    public ResourceRequirementsDto Resources { get; set; } = new();
}

public class ThresholdValuesDto
{
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
    public decimal? TargetValue { get; set; }
    public decimal? WarningValue { get; set; }
    public decimal? CriticalValue { get; set; }
}

public class ConfigurationSettingsDto
{
    public bool Enabled { get; set; }
    public string Mode { get; set; } = "";
    public int? TimeoutSeconds { get; set; }
    public int? RetryCount { get; set; }
    public List<string> Features { get; set; } = new();
}

public class ResourceRequirementsDto
{
    public decimal? MemoryMB { get; set; }
    public decimal? CpuPercent { get; set; }
    public decimal? DiskSpaceMB { get; set; }
    public int? ThreadCount { get; set; }
}