namespace SailNexus.Infrastructure;

public interface IConfigurationAuditService
{
    Task<ConfigurationAuditResult> PerformConfigurationAuditAsync(CancellationToken cancellationToken = default);

    Task<DatabaseConfigurationResult> ValidateDatabaseConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ExternalServiceConfigurationResult> ValidateExternalServiceConfigurationAsync(CancellationToken cancellationToken = default);

    Task<SecurityConfigurationResult> ValidateSecurityConfigurationAsync(CancellationToken cancellationToken = default);

    Task<PerformanceConfigurationResult> ValidatePerformanceConfigurationAsync(CancellationToken cancellationToken = default);

    Task<LoggingConfigurationResult> ValidateLoggingConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Check for configuration inconsistencies
    /// </summary>
    Task<ConfigurationConsistencyResult> CheckConfigurationConsistencyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Validate environment-specific settings
    /// </summary>
    Task<EnvironmentConfigurationResult> ValidateEnvironmentConfigurationAsync(CancellationToken cancellationToken = default);

    Task<List<ConfigurationRecommendation>> GenerateConfigurationRecommendationsAsync(CancellationToken cancellationToken = default);

    Task<ConfigurationValidationResult> ValidateConfigurationValuesAsync(CancellationToken cancellationToken = default);
}

public class ConfigurationAuditResult
{
    public DateTime AuditDate { get; set; } = DateTime.UtcNow;
    public ConfigurationHealth OverallHealth { get; set; }
    public double OverallScore { get; set; }
    public List<ConfigurationIssue> CriticalIssues { get; set; } = new();
    public List<ConfigurationIssue> WarningIssues { get; set; } = new();
    public List<ConfigurationIssue> InfoIssues { get; set; } = new();
    public Dictionary<string, ConfigurationModuleResult> ModuleResults { get; set; } = new();
    public List<ConfigurationRecommendation> Recommendations { get; set; } = new();
}

public class DatabaseConfigurationResult
{
    public bool IsValid { get; set; }
    public List<string> ConnectionStrings { get; set; } = new();
    public bool IsConnectionPoolingEnabled { get; set; }
    public bool IsRetryLogicEnabled { get; set; }
    public int CommandTimeout { get; set; }
    public int MaxRetryCount { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class ExternalServiceConfigurationResult
{
    public Dictionary<string, ExternalServiceConfig> Services { get; set; } = new();
    public List<string> MissingServices { get; set; } = new();
    public List<string> MisconfiguredServices { get; set; } = new();
    public bool AreTimeoutsAppropriate { get; set; }
    public bool AreRetryPoliciesConfigured { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class SecurityConfigurationResult
{
    public bool IsJwtConfigurationSecure { get; set; }
    public bool IsHttpsEnforced { get; set; }
    public bool AreCorsSettingsSecure { get; set; }
    public bool IsPasswordPolicyStrong { get; set; }
    public bool IsRateLimitingEnabled { get; set; }
    public bool AreSecurityHeadersConfigured { get; set; }
    public List<string> SecurityIssues { get; set; } = new();
    public List<string> SecurityRecommendations { get; set; } = new();
}

public class PerformanceConfigurationResult
{
    public bool IsResponseCompressionEnabled { get; set; }
    public bool IsCachingConfigured { get; set; }
    public bool IsConnectionPoolingOptimized { get; set; }
    public bool AreTimeoutsAppropriate { get; set; }
    public bool IsMemoryLimitConfigured { get; set; }
    public List<string> PerformanceIssues { get; set; } = new();
    public List<string> PerformanceRecommendations { get; set; } = new();
}

public class LoggingConfigurationResult
{
    public bool IsStructuredLoggingEnabled { get; set; }
    public bool IsLogLevelAppropriate { get; set; }
    public bool IsLogRetentionConfigured { get; set; }
    public bool IsSecurityLoggingEnabled { get; set; }
    public bool IsPerformanceLoggingEnabled { get; set; }
    public List<string> LoggingIssues { get; set; } = new();
    public List<string> LoggingRecommendations { get; set; } = new();
}

public class ConfigurationConsistencyResult
{
    public bool IsConsistent { get; set; }
    public List<ConfigurationInconsistency> Inconsistencies { get; set; } = new();
    public List<ConfigurationConflict> Conflicts { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class EnvironmentConfigurationResult
{
    public string Environment { get; set; } = string.Empty;
    public bool IsEnvironmentSpecificConfigurationPresent { get; set; }
    public bool AreProductionSettingsSecure { get; set; }
    public bool AreDevelopmentSettingsAppropriate { get; set; }
    public List<string> EnvironmentIssues { get; set; } = new();
    public List<string> EnvironmentRecommendations { get; set; } = new();
}

public class ConfigurationValidationResult
{
    public bool IsValid { get; set; }
    public List<ConfigurationValueIssue> ValueIssues { get; set; } = new();
    public List<string> MissingRequiredValues { get; set; } = new();
    public List<string> InvalidValues { get; set; } = new();
    public List<string> OutOfRangeValues { get; set; } = new();
}

// Supporting classes
public class ConfigurationIssue
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ConfigurationSeverity Severity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string ConfigurationKey { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public string RecommendedValue { get; set; } = string.Empty;
    public List<string> Remediation { get; set; } = new();
}

public class ConfigurationRecommendation
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ConfigurationPriority Priority { get; set; }
    public string Category { get; set; } = string.Empty;
    public List<string> Steps { get; set; } = new();
    public string ExpectedBenefit { get; set; } = string.Empty;
    public string ConfigurationKey { get; set; } = string.Empty;
    public string RecommendedValue { get; set; } = string.Empty;
}

public class ConfigurationModuleResult
{
    public string ModuleName { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public double Score { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public Dictionary<string, string> ConfigurationValues { get; set; } = new();
}

public class ExternalServiceConfig
{
    public string ServiceName { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public int Timeout { get; set; }
    public int RetryCount { get; set; }
    public bool IsConfigured { get; set; }
    public bool IsHealthy { get; set; }
    public List<string> Issues { get; set; } = new();
}

public class ConfigurationInconsistency
{
    public string Description { get; set; } = string.Empty;
    public List<string> AffectedKeys { get; set; } = new();
    public string Impact { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
}

public class ConfigurationConflict
{
    public string Description { get; set; } = string.Empty;
    public string Key1 { get; set; } = string.Empty;
    public string Value1 { get; set; } = string.Empty;
    public string Key2 { get; set; } = string.Empty;
    public string Value2 { get; set; } = string.Empty;
    public string Resolution { get; set; } = string.Empty;
}

public class ConfigurationValueIssue
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Issue { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public ConfigurationSeverity Severity { get; set; }
}

// Enums
public enum ConfigurationHealth
{
    Critical,
    Poor,
    Fair,
    Good,
    Excellent
}

public enum ConfigurationSeverity
{
    Critical,
    High,
    Medium,
    Low,
    Info
}

public enum ConfigurationPriority
{
    Critical,
    High,
    Medium,
    Low
}
