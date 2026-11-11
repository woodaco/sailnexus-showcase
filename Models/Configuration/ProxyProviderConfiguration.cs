using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Supported proxy provider types.
/// </summary>
public enum ProxyProviderType
{
    /// <summary>
    /// IPRoyal residential proxy service.
    /// </summary>
    IPRoyal,

    /// <summary>
    /// Bright Data (formerly Luminati) proxy service.
    /// </summary>
    BrightData,

    /// <summary>
    /// Oxylabs proxy service.
    /// </summary>
    Oxylabs,

    /// <summary>
    /// SmartProxy proxy service.
    /// </summary>
    SmartProxy
}

/// <summary>
/// Configuration for a proxy service provider.
/// Stores credentials and settings for each supported proxy provider.
/// </summary>
public class ProxyProviderConfiguration
{
    /// <summary>
    /// Unique identifier for this configuration.
    /// </summary>
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The proxy provider type.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ProviderType { get; set; } = "IPRoyal";

    /// <summary>
    /// Display name for this provider configuration.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// Whether this provider is enabled and can be used.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    #region Credentials Configuration

    /// <summary>
    /// Configuration key path for looking up credentials from IConfiguration.
    /// Credentials are stored in .env file and accessed via IConfiguration.
    /// Example: "ProxyProviders:IPRoyal" -> reads Username, Password, ApiKey from that section.
    /// </summary>
    [MaxLength(200)]
    public string? CredentialsConfigKey { get; set; }

    /// <summary>
    /// Runtime-populated username from configuration. NOT stored in database.
    /// Loaded from {CredentialsConfigKey}:Username in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? Username { get; set; }

    /// <summary>
    /// Runtime-populated password from configuration. NOT stored in database.
    /// Loaded from {CredentialsConfigKey}:Password in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? Password { get; set; }

    /// <summary>
    /// Runtime-populated API key from configuration. NOT stored in database.
    /// Loaded from {CredentialsConfigKey}:ApiKey in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? ApiKey { get; set; }

    #endregion

    #region Endpoint Configuration

    /// <summary>
    /// The proxy server hostname.
    /// Example: "rotating-residential.iproyal.com"
    /// </summary>
    [MaxLength(500)]
    public string? ProxyHost { get; set; }

    /// <summary>
    /// The proxy server port.
    /// </summary>
    public int ProxyPort { get; set; } = 32101;

    /// <summary>
    /// Protocol to use for the proxy connection.
    /// Options: http, https, socks5
    /// </summary>
    [MaxLength(20)]
    public string Protocol { get; set; } = "http";

    #endregion

    #region Proxy Settings

    /// <summary>
    /// Country code for geo-targeting (e.g., "us", "gb", "de").
    /// Leave empty for any country.
    /// </summary>
    [MaxLength(10)]
    public string? Country { get; set; }

    /// <summary>
    /// City for geo-targeting.
    /// Leave empty for any city.
    /// </summary>
    [MaxLength(100)]
    public string? City { get; set; }

    /// <summary>
    /// State/region for geo-targeting.
    /// Leave empty for any state.
    /// </summary>
    [MaxLength(100)]
    public string? State { get; set; }

    /// <summary>
    /// Session type: "rotating" for new IP per request, "sticky" for persistent sessions.
    /// </summary>
    [MaxLength(20)]
    public string SessionType { get; set; } = "rotating";

    /// <summary>
    /// Session duration in minutes for sticky sessions.
    /// </summary>
    public int SessionDurationMinutes { get; set; } = 10;

    /// <summary>
    /// Whether to use residential proxies (more expensive but less detectable).
    /// </summary>
    public bool UseResidential { get; set; } = true;

    /// <summary>
    /// Whether to use datacenter proxies (cheaper but more detectable).
    /// </summary>
    public bool UseDatacenter { get; set; } = false;

    /// <summary>
    /// Whether to use mobile proxies (most expensive but least detectable).
    /// </summary>
    public bool UseMobile { get; set; } = false;

    #endregion

    #region Rate Limiting

    /// <summary>
    /// Maximum requests per minute through this provider.
    /// 0 means unlimited.
    /// </summary>
    public int MaxRequestsPerMinute { get; set; } = 0;

    /// <summary>
    /// Maximum concurrent connections through this provider.
    /// </summary>
    public int MaxConcurrentConnections { get; set; } = 10;

    public int ConnectionTimeoutSeconds { get; set; } = 30;

    #endregion

    #region Health & Metrics

    /// <summary>
    /// Total number of requests made through this provider.
    /// </summary>
    public long TotalRequests { get; set; } = 0;

    /// <summary>
    /// Number of successful requests.
    /// </summary>
    public long SuccessfulRequests { get; set; } = 0;

    /// <summary>
    /// Number of failed requests.
    /// </summary>
    public long FailedRequests { get; set; } = 0;

    public double AverageResponseTimeMs { get; set; } = 0;

    /// <summary>
    /// Last time this provider was used.
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    /// <summary>
    /// Last error message encountered.
    /// </summary>
    [MaxLength(1000)]
    public string? LastErrorMessage { get; set; }

    /// <summary>
    /// Last time an error occurred.
    /// </summary>
    public DateTime? LastErrorAt { get; set; }

    #endregion

    #region Audit Fields

    /// <summary>
    /// Timestamp when this configuration was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp when this configuration was last updated.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion

    #region Helper Methods

    /// <summary>
    /// Gets the parsed provider type as an enum value.
    /// </summary>
    public ProxyProviderType ProviderTypeEnum =>
        Enum.TryParse<ProxyProviderType>(ProviderType, true, out var result)
            ? result
            : ProxyProviderType.IPRoyal;

    /// <summary>
    /// Builds the full proxy URL with authentication.
    /// Format: protocol://username:password@host:port
    /// </summary>
    public string BuildProxyUrl()
    {
        if (string.IsNullOrEmpty(ProxyHost))
            return "";

        var auth = !string.IsNullOrEmpty(Username) && !string.IsNullOrEmpty(Password)
            ? $"{Uri.EscapeDataString(Username)}:{Uri.EscapeDataString(Password)}@"
            : "";

        return $"{Protocol}://{auth}{ProxyHost}:{ProxyPort}";
    }

    /// <summary>
    /// Builds the proxy URL with provider-specific session/country parameters.
    /// Different providers have different URL formats for these options.
    /// </summary>
    public string BuildProxyUrlWithOptions()
    {
        if (string.IsNullOrEmpty(ProxyHost) || string.IsNullOrEmpty(Username))
            return BuildProxyUrl();

        var username = Username;

        // Build provider-specific username format with options
        switch (ProviderTypeEnum)
        {
            case ProxyProviderType.IPRoyal:
                // IPRoyal format: username_country-us_session-abc123_streaming-1
                var iproyalOptions = new List<string>();
                if (!string.IsNullOrEmpty(Country))
                    iproyalOptions.Add($"country-{Country.ToLowerInvariant()}");
                if (SessionType == "sticky")
                    iproyalOptions.Add($"session-{Guid.NewGuid():N}");
                if (iproyalOptions.Count > 0)
                    username = $"{Username}_{string.Join("_", iproyalOptions)}";
                break;

            case ProxyProviderType.BrightData:
                // BrightData format: username-country-us-session-12345
                var brightOptions = new List<string>();
                if (!string.IsNullOrEmpty(Country))
                    brightOptions.Add($"country-{Country.ToLowerInvariant()}");
                if (SessionType == "sticky")
                    brightOptions.Add($"session-{Guid.NewGuid():N}");
                if (brightOptions.Count > 0)
                    username = $"{Username}-{string.Join("-", brightOptions)}";
                break;

            case ProxyProviderType.Oxylabs:
                // Oxylabs format: customer-username-cc-us-sessid-12345
                var oxyOptions = new List<string>();
                if (!string.IsNullOrEmpty(Country))
                    oxyOptions.Add($"cc-{Country.ToLowerInvariant()}");
                if (SessionType == "sticky")
                    oxyOptions.Add($"sessid-{Guid.NewGuid():N}");
                if (oxyOptions.Count > 0)
                    username = $"customer-{Username}-{string.Join("-", oxyOptions)}";
                else
                    username = $"customer-{Username}";
                break;

            case ProxyProviderType.SmartProxy:
                // SmartProxy format: user-username-country-us-session-12345
                var smartOptions = new List<string>();
                if (!string.IsNullOrEmpty(Country))
                    smartOptions.Add($"country-{Country.ToLowerInvariant()}");
                if (SessionType == "sticky")
                    smartOptions.Add($"session-{Guid.NewGuid():N}");
                if (smartOptions.Count > 0)
                    username = $"user-{Username}-{string.Join("-", smartOptions)}";
                else
                    username = $"user-{Username}";
                break;
        }

        var auth = !string.IsNullOrEmpty(Password)
            ? $"{Uri.EscapeDataString(username)}:{Uri.EscapeDataString(Password)}@"
            : $"{Uri.EscapeDataString(username)}@";

        return $"{Protocol}://{auth}{ProxyHost}:{ProxyPort}";
    }

    /// <summary>
    /// Calculates the success rate as a percentage.
    /// </summary>
    public double SuccessRate =>
        TotalRequests > 0
            ? (double)SuccessfulRequests / TotalRequests * 100
            : 0;

    /// <summary>
    /// Validates the configuration and returns any validation errors.
    /// </summary>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Name))
            errors.Add("Name is required.");

        if (!Enum.TryParse<ProxyProviderType>(ProviderType, true, out _))
            errors.Add($"Invalid ProviderType: {ProviderType}. Valid options: IPRoyal, BrightData, Oxylabs, SmartProxy.");

        if (IsEnabled)
        {
            if (string.IsNullOrWhiteSpace(ProxyHost))
                errors.Add("Proxy host is required when provider is enabled.");

            if (ProxyPort <= 0 || ProxyPort > 65535)
                errors.Add("Proxy port must be between 1 and 65535.");

            // Credentials come from .env via CredentialsConfigKey - verify config key is set
            if (string.IsNullOrWhiteSpace(CredentialsConfigKey))
                errors.Add("CredentialsConfigKey is required when provider is enabled (points to .env credentials).");
        }

        if (MaxConcurrentConnections < 1 || MaxConcurrentConnections > 1000)
            errors.Add("MaxConcurrentConnections must be between 1 and 1000.");

        if (ConnectionTimeoutSeconds < 1 || ConnectionTimeoutSeconds > 300)
            errors.Add("ConnectionTimeoutSeconds must be between 1 and 300.");

        if (SessionDurationMinutes < 1 || SessionDurationMinutes > 60)
            errors.Add("SessionDurationMinutes must be between 1 and 60.");

        return errors;
    }

    /// <summary>
    /// Creates a default configuration for a provider type.
    /// </summary>
    public static ProxyProviderConfiguration CreateDefault(ProxyProviderType providerType)
    {
        return providerType switch
        {
            ProxyProviderType.IPRoyal => new ProxyProviderConfiguration
            {
                ProviderType = "IPRoyal",
                Name = "IPRoyal Residential",
                ProxyHost = "rotating-residential.iproyal.com",
                ProxyPort = 32101,
                Protocol = "http",
                UseResidential = true,
                SessionType = "rotating"
            },
            ProxyProviderType.BrightData => new ProxyProviderConfiguration
            {
                ProviderType = "BrightData",
                Name = "Bright Data Residential",
                ProxyHost = "brd.superproxy.io",
                ProxyPort = 22225,
                Protocol = "http",
                UseResidential = true,
                SessionType = "rotating"
            },
            ProxyProviderType.Oxylabs => new ProxyProviderConfiguration
            {
                ProviderType = "Oxylabs",
                Name = "Oxylabs Residential",
                ProxyHost = "pr.oxylabs.io",
                ProxyPort = 7777,
                Protocol = "http",
                UseResidential = true,
                SessionType = "rotating"
            },
            ProxyProviderType.SmartProxy => new ProxyProviderConfiguration
            {
                ProviderType = "SmartProxy",
                Name = "SmartProxy Residential",
                ProxyHost = "gate.smartproxy.com",
                ProxyPort = 10000,
                Protocol = "http",
                UseResidential = true,
                SessionType = "rotating"
            },
            _ => new ProxyProviderConfiguration()
        };
    }

    #endregion
}
