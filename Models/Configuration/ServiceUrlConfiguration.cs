namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for external service URLs.
/// Stores both internal (Docker) and external (localhost) URLs.
/// - Internal URLs: Used by Python service running in Docker (e.g., qdrant:6333)
/// - External URLs: Used by ASP.NET when running on host (e.g., localhost:6333)
/// </summary>
public class ServiceUrlConfiguration
{
    public int Id { get; set; }

    // ==================== INTERNAL URLs (for Python/Docker) ====================

    /// <summary>
    /// Qdrant URL for Python service in Docker (e.g., http://qdrant:6333)
    /// </summary>
    public string QdrantUrl { get; set; } = "http://localhost:6333";

    /// <summary>
    /// FlareSolverr URL for Python service in Docker (e.g., http://flaresolverr:8191)
    /// </summary>
    public string FlareSolverrUrl { get; set; } = "http://localhost:8191";

    /// <summary>
    /// Backend API URL for Python service callbacks (e.g., http://backend:80 or http://host.docker.internal:7107)
    /// </summary>
    public string BackendUrl { get; set; } = "http://localhost:5000";

    /// <summary>
    /// Redis URL for Python service in Docker (e.g., redis://redis:6379)
    /// </summary>
    public string RedisUrl { get; set; } = "redis://localhost:6379";

    // ==================== EXTERNAL URLs (for ASP.NET on host) ====================

    /// <summary>
    /// Qdrant URL for ASP.NET when running on host (e.g., http://localhost:6333)
    /// </summary>
    public string QdrantUrlExternal { get; set; } = "http://localhost:6333";

    /// <summary>
    /// FlareSolverr URL for ASP.NET when running on host (e.g., http://localhost:8191)
    /// </summary>
    public string FlareSolverrUrlExternal { get; set; } = "http://localhost:8191";

    /// <summary>
    /// Redis URL for ASP.NET when running on host (e.g., redis://localhost:6379)
    /// </summary>
    public string RedisUrlExternal { get; set; } = "redis://localhost:6379";

    // ==================== Feature Flags ====================

    /// <summary>
    /// Whether Qdrant is enabled
    /// </summary>
    public bool QdrantEnabled { get; set; } = true;

    /// <summary>
    /// Whether Redis is enabled
    /// </summary>
    public bool RedisEnabled { get; set; } = true;

    /// <summary>
    /// Whether FlareSolverr is enabled
    /// </summary>
    public bool FlareSolverrEnabled { get; set; } = true;

    // ==================== Timeout Settings ====================

    /// <summary>
    /// Connection timeout in seconds for external services
    /// </summary>
    public int ConnectionTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Read timeout in seconds for external services
    /// </summary>
    public int ReadTimeoutSeconds { get; set; } = 60;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // ==================== Helper Methods ====================

    /// <summary>
    /// Detects if the application is running inside Docker
    /// </summary>
    private static bool IsRunningInDocker()
    {
        // Check for Docker environment file
        if (File.Exists("/.dockerenv"))
            return true;

        // Check for Docker-specific environment variable
        var dotnetRunningInContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER");
        if (!string.IsNullOrEmpty(dotnetRunningInContainer) && dotnetRunningInContainer.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    /// <summary>
    /// Gets the effective Qdrant URL based on current environment
    /// </summary>
    public string GetEffectiveQdrantUrl() => IsRunningInDocker() ? QdrantUrl : QdrantUrlExternal;

    /// <summary>
    /// Gets the effective FlareSolverr URL based on current environment
    /// </summary>
    public string GetEffectiveFlareSolverrUrl() => IsRunningInDocker() ? FlareSolverrUrl : FlareSolverrUrlExternal;

    /// <summary>
    /// Gets the effective Redis URL based on current environment
    /// </summary>
    public string GetEffectiveRedisUrl() => IsRunningInDocker() ? RedisUrl : RedisUrlExternal;
}
