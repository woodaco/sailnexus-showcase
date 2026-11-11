namespace SailNexus.Infrastructure;

public interface ISecurityAuditService
{
    Task<SecurityAuditResult> PerformSecurityAuditAsync(CancellationToken cancellationToken = default);

    Task<AuthenticationAuditResult> AuditAuthenticationAsync(CancellationToken cancellationToken = default);

    Task<ApiSecurityAuditResult> AuditApiEndpointsAsync(CancellationToken cancellationToken = default);

    Task<DataProtectionAuditResult> AuditDataProtectionAsync(CancellationToken cancellationToken = default);

    Task<NetworkSecurityAuditResult> AuditNetworkSecurityAsync(CancellationToken cancellationToken = default);

    Task<SecurityHeadersAuditResult> AuditSecurityHeadersAsync(CancellationToken cancellationToken = default);

    Task<VulnerabilityAuditResult> AuditVulnerabilitiesAsync(CancellationToken cancellationToken = default);

    Task<SecretsAuditResult> AuditSecretsAsync(CancellationToken cancellationToken = default);

    Task<SecurityLoggingAuditResult> AuditSecurityLoggingAsync(CancellationToken cancellationToken = default);

    Task<SecurityComplianceReport> GenerateComplianceReportAsync(CancellationToken cancellationToken = default);
}

public class SecurityAuditResult
{
    public DateTime AuditDate { get; set; } = DateTime.UtcNow;
    public SecurityLevel OverallSecurityLevel { get; set; }
    public List<SecurityIssue> CriticalIssues { get; set; } = new();
    public List<SecurityIssue> HighIssues { get; set; } = new();
    public List<SecurityIssue> MediumIssues { get; set; } = new();
    public List<SecurityIssue> LowIssues { get; set; } = new();
    public List<SecurityRecommendation> Recommendations { get; set; } = new();
    public Dictionary<string, SecurityModuleResult> ModuleResults { get; set; } = new();
    public SecurityScore Score { get; set; } = new();
}

public class AuthenticationAuditResult
{
    public bool IsJwtConfigurationSecure { get; set; }
    public bool IsPasswordPolicyStrong { get; set; }
    public bool IsMultiFactorAuthEnabled { get; set; }
    public bool IsAccountLockoutEnabled { get; set; }
    public bool IsTokenRotationEnabled { get; set; }
    public List<string> WeakPasswordPolicies { get; set; } = new();
    public List<string> MissingAuthenticationFeatures { get; set; } = new();
    public Dictionary<string, bool> AuthenticationChecks { get; set; } = new();
}

public class ApiSecurityAuditResult
{
    public int TotalEndpoints { get; set; }
    public int UnsecuredEndpoints { get; set; }
    public int WeaklySecuredEndpoints { get; set; }
    public List<UnsecuredEndpoint> UnsecuredEndpointDetails { get; set; } = new();
    public List<SecurityVulnerability> FoundVulnerabilities { get; set; } = new();
    public bool IsInputValidationEnabled { get; set; }
    public bool IsOutputEncodingEnabled { get; set; }
    public bool IsRateLimitingEnabled { get; set; }
    public bool IsCsrfProtectionEnabled { get; set; }
}

public class DataProtectionAuditResult
{
    public bool IsDataEncryptionEnabled { get; set; }
    public bool IsDataAtRestEncrypted { get; set; }
    public bool IsDataInTransitEncrypted { get; set; }
    public bool IsPersonalDataProtected { get; set; }
    public List<string> UnencryptedDataSources { get; set; } = new();
    public List<string> DataProtectionIssues { get; set; } = new();
    public EncryptionStrength EncryptionStrength { get; set; }
}

public class NetworkSecurityAuditResult
{
    public bool IsHttpsEnforced { get; set; }
    public bool IsHstsEnabled { get; set; }
    public bool IsCorsConfiguredSecurely { get; set; }
    public bool IsTlsVersionSecure { get; set; }
    public List<string> OpenPorts { get; set; } = new();
    public List<string> NetworkSecurityIssues { get; set; } = new();
    public CorsConfiguration CorsConfig { get; set; } = new();
}

public class SecurityHeadersAuditResult
{
    public Dictionary<string, bool> RequiredHeaders { get; set; } = new();
    public Dictionary<string, string> HeaderValues { get; set; } = new();
    public List<string> MissingHeaders { get; set; } = new();
    public List<string> WeakHeaders { get; set; } = new();
    public SecurityHeadersScore Score { get; set; } = new();
}

public class VulnerabilityAuditResult
{
    public List<SecurityVulnerability> Vulnerabilities { get; set; } = new();
    public int CriticalVulnerabilities { get; set; }
    public int HighVulnerabilities { get; set; }
    public int MediumVulnerabilities { get; set; }
    public int LowVulnerabilities { get; set; }
    public Dictionary<string, int> VulnerabilityTypes { get; set; } = new();
}

public class SecretsAuditResult
{
    public int TotalSecrets { get; set; }
    public int WeakSecrets { get; set; }
    public int ExposedSecrets { get; set; }
    public List<string> WeakSecretDetails { get; set; } = new();
    public List<string> ExposedSecretDetails { get; set; } = new();
    public bool IsSecretRotationEnabled { get; set; }
    public bool IsSecretEncryptionEnabled { get; set; }
}

public class SecurityLoggingAuditResult
{
    public bool IsSecurityLoggingEnabled { get; set; }
    public bool IsLogIntegrityProtected { get; set; }
    public bool IsLogRetentionConfigured { get; set; }
    public bool IsSecurityEventMonitoringEnabled { get; set; }
    public List<string> MissingSecurityLogs { get; set; } = new();
    public List<string> SecurityLoggingIssues { get; set; } = new();
}

public class SecurityComplianceReport
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, SecurityComplianceResult> ComplianceResults { get; set; } = new();
    public List<ComplianceRequirement> UnmetRequirements { get; set; } = new();
    public double OverallComplianceScore { get; set; }
}

// Supporting classes
public class SecurityIssue
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SecuritySeverity Severity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
    public List<string> Remediation { get; set; } = new();
    public string CweId { get; set; } = string.Empty;
    public string OwaspCategory { get; set; } = string.Empty;
}

public class SecurityRecommendation
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Priority Priority { get; set; }
    public string Category { get; set; } = string.Empty;
    public List<string> Steps { get; set; } = new();
    public string EstimatedEffort { get; set; } = string.Empty;
}

public class SecurityModuleResult
{
    public string ModuleName { get; set; } = string.Empty;
    public bool Passed { get; set; }
    public double Score { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class SecurityScore
{
    public double Overall { get; set; }
    public double Authentication { get; set; }
    public double Authorization { get; set; }
    public double DataProtection { get; set; }
    public double NetworkSecurity { get; set; }
    public double InputValidation { get; set; }
    public double OutputEncoding { get; set; }
    public double ErrorHandling { get; set; }
    public double Logging { get; set; }
}

public class UnsecuredEndpoint
{
    public string Path { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public List<string> SecurityIssues { get; set; } = new();
    public bool RequiresAuthentication { get; set; }
    public bool RequiresAuthorization { get; set; }
    public bool HasInputValidation { get; set; }
    public bool HasOutputEncoding { get; set; }
}

public class SecurityVulnerability
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SecuritySeverity Severity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string CweId { get; set; } = string.Empty;
    public string CvssScore { get; set; } = string.Empty;
    public List<string> Remediation { get; set; } = new();
}

// CorsConfiguration moved to avoid duplicate - using existing definition from another file

public class SecurityHeadersScore
{
    public double Overall { get; set; }
    public Dictionary<string, double> HeaderScores { get; set; } = new();
    public string Grade { get; set; } = string.Empty;
}

/// <summary>
/// Outcome of a security-audit compliance check (OWASP, NIST, etc).
/// Distinct from <see cref="SailNexus.DTOs.Analytics.ComplianceResult"/>,
/// which describes data-quality compliance for a boat listing.
/// </summary>
public class SecurityComplianceResult
{
    public string Standard { get; set; } = string.Empty;
    public bool IsCompliant { get; set; }
    public double Score { get; set; }
    public List<string> Issues { get; set; } = new();
}

public class ComplianceRequirement
{
    public string Standard { get; set; } = string.Empty;
    public string Requirement { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsMet { get; set; }
    public string Gap { get; set; } = string.Empty;
}

// Enums
public enum SecurityLevel
{
    Critical,
    High,
    Medium,
    Low,
    Secure
}

public enum SecuritySeverity
{
    Critical,
    High,
    Medium,
    Low,
    Info
}

public enum Priority
{
    Critical,
    High,
    Medium,
    Low
}

public enum EncryptionStrength
{
    None,
    Weak,
    Medium,
    Strong,
    VeryStrong
}
