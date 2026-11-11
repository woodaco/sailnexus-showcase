namespace SailNexus.DTOs.Configuration;

public class ProxyProviderConfigurationDto
{
    public int Id { get; set; }
    public string ProviderType { get; set; } = "IPRoyal";
    public string Name { get; set; } = "";
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Configuration key path for credentials (e.g., "ProxyProviders:IPRoyal").
    /// Credentials are stored in .env and accessed via IConfiguration.
    /// </summary>
    public string? CredentialsConfigKey { get; set; }

    /// <summary>
    /// Whether credentials are configured (read-only, derived from checking IConfiguration).
    /// </summary>
    public bool HasCredentials { get; set; }

    // Endpoint Configuration
    public string? ProxyHost { get; set; }
    public int ProxyPort { get; set; } = 32101;
    public string Protocol { get; set; } = "http";

    // Proxy Settings
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string SessionType { get; set; } = "rotating";
    public int SessionDurationMinutes { get; set; } = 10;
    public bool UseResidential { get; set; } = true;
    public bool UseDatacenter { get; set; } = false;
    public bool UseMobile { get; set; } = false;

    // Rate Limiting
    public int MaxRequestsPerMinute { get; set; } = 0;
    public int MaxConcurrentConnections { get; set; } = 10;
    public int ConnectionTimeoutSeconds { get; set; } = 30;

    // Health & Metrics (read-only)
    public long TotalRequests { get; set; } = 0;
    public long SuccessfulRequests { get; set; } = 0;
    public long FailedRequests { get; set; } = 0;
    public double AverageResponseTimeMs { get; set; } = 0;
    public double SuccessRate { get; set; } = 0;
    public DateTime? LastUsedAt { get; set; }
    public string? LastErrorMessage { get; set; }
    public DateTime? LastErrorAt { get; set; }

    // Audit Fields
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for creating a proxy provider configuration.
/// </summary>
public class CreateProxyProviderConfigurationRequest
{
    public string ProviderType { get; set; } = "IPRoyal";
    public string Name { get; set; } = "";
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Configuration key path for credentials (e.g., "ProxyProviders:IPRoyal").
    /// Credentials are stored in .env and accessed via IConfiguration.
    /// </summary>
    public string? CredentialsConfigKey { get; set; }

    // Endpoint Configuration
    public string? ProxyHost { get; set; }
    public int ProxyPort { get; set; } = 32101;
    public string Protocol { get; set; } = "http";

    // Proxy Settings
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string SessionType { get; set; } = "rotating";
    public int SessionDurationMinutes { get; set; } = 10;
    public bool UseResidential { get; set; } = true;
    public bool UseDatacenter { get; set; } = false;
    public bool UseMobile { get; set; } = false;

    // Rate Limiting
    public int MaxRequestsPerMinute { get; set; } = 0;
    public int MaxConcurrentConnections { get; set; } = 10;
    public int ConnectionTimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// Request DTO for updating a proxy provider configuration.
/// </summary>
public class UpdateProxyProviderConfigurationRequest
{
    public string? ProviderType { get; set; }
    public string? Name { get; set; }
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Configuration key path for credentials (e.g., "ProxyProviders:IPRoyal").
    /// Credentials are stored in .env and accessed via IConfiguration.
    /// </summary>
    public string? CredentialsConfigKey { get; set; }

    // Endpoint Configuration
    public string? ProxyHost { get; set; }
    public int? ProxyPort { get; set; }
    public string? Protocol { get; set; }

    // Proxy Settings
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? SessionType { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public bool? UseResidential { get; set; }
    public bool? UseDatacenter { get; set; }
    public bool? UseMobile { get; set; }

    // Rate Limiting
    public int? MaxRequestsPerMinute { get; set; }
    public int? MaxConcurrentConnections { get; set; }
    public int? ConnectionTimeoutSeconds { get; set; }
}

/// <summary>
/// Simplified DTO for Python service to get proxy configuration.
/// Includes only the fields needed for proxy connection.
/// </summary>
public class ProxyProviderForPythonDto
{
    public int Id { get; set; }
    public string ProviderType { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsEnabled { get; set; }

    // Connection details
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? ProxyHost { get; set; }
    public int ProxyPort { get; set; }
    public string Protocol { get; set; } = "http";

    // Settings for proxy URL building
    public string? Country { get; set; }
    public string SessionType { get; set; } = "rotating";
    public int SessionDurationMinutes { get; set; }

    // The fully constructed proxy URL with options
    public string ProxyUrl { get; set; } = "";

    // Rate limiting
    public int MaxRequestsPerMinute { get; set; }
    public int MaxConcurrentConnections { get; set; }
    public int ConnectionTimeoutSeconds { get; set; }
}
