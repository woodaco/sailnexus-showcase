namespace SailNexus.DTOs.Analytics.DataQuality;

public class QualityAssessmentConfig
{
    public Dictionary<string, double> QualityThresholds { get; set; } = new();
    public Dictionary<string, double> FieldWeights { get; set; } = new();
    public bool EnableMLFeatures { get; set; } = true;
    public bool EnableAdvancedValidation { get; set; } = true;
}
