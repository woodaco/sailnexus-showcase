namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for all configuration key strings used in
/// IConfiguration access, GetSection(), and environment variable names.
/// </summary>
public static class ConfigurationKeys
{
    // ── Environment Variables / Top-Level Keys ──────────────────────────────
    public const string FrontendUrl = "FRONTEND_URL";
    public const string BackendBaseUrl = "BACKEND_BASE_URL";
    public const string AppBaseUrl = "App:BaseUrl";

    // ── JWT ─────────────────────────────────────────────────────────────────
    public const string JwtSection = "Jwt";
    public const string JwtKey = "Jwt:Key";
    public const string JwtIssuer = "Jwt:Issuer";
    public const string JwtAudience = "Jwt:Audience";

    // ── CORS ────────────────────────────────────────────────────────────────
    public const string CorsAllowedOrigins = "Cors:AllowedOrigins";

    // ── Security ────────────────────────────────────────────────────────────
    public const string SecurityCsrfProtection = "Security:CsrfProtection";
    public const string SecurityPasswordPolicy = "Security:PasswordPolicy";
    public const string SecurityMonitoring = "Security:Monitoring";
    public const string SecurityApiSecurity = "Security:ApiSecurity";
    public const string SecurityApiSecurityCors = "Security:ApiSecurity:CorsConfiguration";
    public const string SecurityApiKeys = "Security:ApiKeys";

    // ── Rate Limiting ───────────────────────────────────────────────────────
    public const string RateLimiting = "RateLimiting";
    public const string RateLimitingSkipPaths = "RateLimiting:SkipPaths";
    public const string RateLimitingRefreshTokenPermitLimit = "RateLimiting:RefreshToken:PermitLimit";
    public const string RateLimitingRefreshTokenWindowMinutes = "RateLimiting:RefreshToken:WindowMinutes";

    // ── Services ────────────────────────────────────────────────────────────
    public const string PythonScraperService = "PythonScraperService";
    public const string WatchedBoatRescrape = "WatchedBoatRescrape";
    public const string ServiceDiscovery = "ServiceDiscovery";
    public const string FlareSolverr = "FlareSolverr";
    public const string SemanticIntelligence = "SemanticIntelligence";

    // ── Reverse Proxy ───────────────────────────────────────────────────────
    public const string ReverseProxyEnabled = "ReverseProxy:Enabled";

    // ── Quality ─────────────────────────────────────────────────────────────
    public const string QualityThresholds = "QualityThresholds";
    public const string QualityAlertsEmailRecipients = "QualityAlerts:Email:Recipients";

    // ── Database Config Cache Keys (used in DatabaseConfigurationProvider) ──
    public const string ConfigLlm = "config:llm";
    public const string ConfigServiceUrl = "config:serviceurl";
    public const string ConfigScraperService = "config:scraperservice";
    public const string ConfigImageProcessing = "config:imageprocessing";
    public const string ConfigQualityThresholds = "config:qualitythresholds";
    public const string ConfigResilience = "config:resilience";
    public const string ConfigJobExecution = "config:jobexecution";
    public const string ConfigSignalR = "config:signalr";
    public const string ConfigMarketAnalysis = "config:marketanalysis";
    public const string ConfigCache = "config:cache";
    public const string ConfigAlertPolling = "config:alertpolling";
    public const string ConfigAuthentication = "config:authentication";
    public const string ConfigExternalService = "config:externalservice";
    public const string ConfigScrapingBehavior = "config:scrapingbehavior";
}
