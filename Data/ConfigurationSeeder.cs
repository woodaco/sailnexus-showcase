using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

/// <summary>
/// Seeder for initial configuration values required for the Python scraper service.
/// These values MUST be seeded before the Python service can start.
///
/// ENVIRONMENT AWARENESS:
/// - In Docker: Uses Docker service names from environment variables (redis, qdrant, flaresolverr, etc.)
/// - In Local Dev: Falls back to localhost URLs
/// </summary>
public static partial class ConfigurationSeeder
{
    // Configuration instance for environment-aware seeding
    private static IConfiguration? _configuration;

    /// <summary>
    /// Sets the configuration for environment-aware URL resolution.
    /// Call this BEFORE seeding to enable Docker-compatible URLs.
    /// </summary>
    public static void SetConfiguration(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Determines if running in Docker based on environment indicators.
    /// </summary>
    private static bool IsRunningInDocker()
    {
        // Check multiple indicators:
        // 1. ASPNETCORE_ENVIRONMENT set to Production (typical for Docker)
        // 2. DOTNET_RUNNING_IN_CONTAINER environment variable
        // 3. Docker-specific service URLs configured (like http://backend:80)
        var environment = _configuration?["ASPNETCORE_ENVIRONMENT"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var runningInContainer = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER");
        var pythonServiceUrl = _configuration?["PythonScraperService:BaseUrl"];

        // If we see Docker service names in configuration, we're definitely in Docker
        if (pythonServiceUrl?.Contains("http://scraper:") == true)
            return true;

        // Check for explicit container indicator
        if (runningInContainer == "true")
            return true;

        return false;
    }

    /// <summary>
    /// Decide whether an expected GGUF file is already usable on disk, so
    /// a reset or fresh DB seed doesn't waste bandwidth re-downloading
    /// bytes that are already there. Returns the status the new
    /// <see cref="Models.Configuration.LlmModelFile"/> row should be
    /// created with, plus the observed size (0 when not adopting).
    ///
    /// Guard rule: adopt only when the file is at least 90% of the
    /// expected size. Truncated / zero-byte leftovers from a previous
    /// failed download get treated as NotStarted so the pipeline
    /// redownloads cleanly.
    /// </summary>
    private static (Models.Configuration.ModelDownloadStatus Status, long ObservedBytes) AdoptFromDiskIfPresent(
        string expectedPath, long expectedBytes, ILogger? logger, string displayName)
    {
        if (!File.Exists(expectedPath))
            return (Models.Configuration.ModelDownloadStatus.NotStarted, 0);

        try
        {
            var info = new FileInfo(expectedPath);
            if (expectedBytes > 0 && info.Length < expectedBytes * 0.9)
            {
                logger?.LogWarning(
                    "Existing file {Path} is {Bytes:N0} bytes, expected ~{Expected:N0}. " +
                    "Treating as corrupt — will re-download.",
                    expectedPath, info.Length, expectedBytes);
                return (Models.Configuration.ModelDownloadStatus.NotStarted, 0);
            }

            logger?.LogInformation(
                "Adopted existing GGUF '{Display}' from disk ({Bytes:N0} bytes) — skipping download",
                displayName, info.Length);
            return (Models.Configuration.ModelDownloadStatus.Complete, info.Length);
        }
        catch (Exception exc)
        {
            logger?.LogWarning(exc,
                "Could not stat existing file {Path}; falling back to download path",
                expectedPath);
            return (Models.Configuration.ModelDownloadStatus.NotStarted, 0);
        }
    }

    /// <summary>
    /// Existing-row version of <see cref="AdoptFromDiskIfPresent"/>. When a
    /// previously-seeded <see cref="Models.Configuration.LlmModelFile"/>
    /// row has <c>Status=NotStarted</c> but the final GGUF is already on
    /// disk (admin copied it, partial DB reset, prior completed download
    /// whose row state never flipped), flip the row to Complete without
    /// forcing a multi-GB redownload. Returns true when the row was
    /// mutated so callers can mark their "changed" flag.
    /// </summary>
    private static bool TryAdoptExistingRowFromDisk(
        Models.Configuration.LlmModelFile row, long expectedBytes, ILogger? logger)
    {
        if (row.Status != Models.Configuration.ModelDownloadStatus.NotStarted) return false;
        if (!File.Exists(row.LocalPath)) return false;

        try
        {
            var info = new FileInfo(row.LocalPath);
            if (expectedBytes > 0 && info.Length < expectedBytes * 0.9)
            {
                logger?.LogWarning(
                    "Existing file {Path} is {Bytes:N0} bytes, expected ~{Expected:N0}. " +
                    "Leaving row NotStarted for redownload.",
                    row.LocalPath, info.Length, expectedBytes);
                return false;
            }

            row.Status = Models.Configuration.ModelDownloadStatus.Complete;
            row.SizeBytes = info.Length;
            row.BytesDownloaded = info.Length;
            row.ProgressPercent = 100;
            row.DownloadError = null;
            logger?.LogInformation(
                "Adopted existing GGUF '{Display}' from disk ({Bytes:N0} bytes) — skipping download",
                row.DisplayName, info.Length);
            return true;
        }
        catch (Exception exc)
        {
            logger?.LogWarning(exc,
                "Could not stat existing file {Path}; leaving row NotStarted",
                row.LocalPath);
            return false;
        }
    }

    /// <summary>
    /// Gets the appropriate URL based on environment (Docker vs Local).
    /// </summary>
    private static string GetEnvironmentAwareUrl(string configKey, string dockerDefault, string localDefault)
    {
        // First try to get from configuration
        var configValue = _configuration?[configKey];
        if (!string.IsNullOrEmpty(configValue))
            return configValue;

        // Fall back based on environment
        return IsRunningInDocker() ? dockerDefault : localDefault;
    }

    /// <summary>
    /// Seeds LLM configuration only if none exists.
    /// User-modified values are preserved - the seeder will not override them.
    /// Note: Server URLs are managed via LlmServers table for load balancing.
    /// </summary>
}
