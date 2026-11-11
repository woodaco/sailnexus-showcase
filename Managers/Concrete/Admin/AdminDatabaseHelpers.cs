using System.Text.Json;
using SailNexus.Managers.Abstract;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Shared helpers used across the three split admin-database managers
/// (<see cref="AdminDatabaseDiagnosticsManager"/>,
/// <see cref="AdminDatabaseResetManager"/>,
/// <see cref="AdminDatabaseClearManager"/>). Anything used by exactly one
/// manager stays private to that manager — only genuinely shared logic
/// lives here.
/// </summary>
internal static class AdminDatabaseHelpers
{
    /// <summary>
    /// Delete every Qdrant collection by calling the Qdrant HTTP API directly.
    /// Used as a fallback when python-scraper is down so reset / clear flows
    /// don't silently leave semantic vectors behind.
    /// </summary>
    public static async Task<(bool Success, int CollectionsDeleted, string? Error)> ClearQdrantDirectAsync(
        IHealthManager healthManager,
        IHttpClientFactory httpClientFactory,
        ILogger logger)
    {
        try
        {
            var serviceUrlConfig = await healthManager.GetServiceUrlConfigurationAsync();
            if (serviceUrlConfig == null || !serviceUrlConfig.QdrantEnabled)
                return (false, 0, "Qdrant is disabled in configuration");

            var effectiveUrl = serviceUrlConfig.GetEffectiveQdrantUrl()?.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(effectiveUrl))
                return (false, 0, "Qdrant URL is not configured");

            var httpClient = httpClientFactory.CreateClient("qdrant-admin");
            httpClient.Timeout = TimeSpan.FromSeconds(15);

            var listResponse = await httpClient.GetAsync($"{effectiveUrl}/collections");
            if (!listResponse.IsSuccessStatusCode)
                return (false, 0, $"List collections returned {(int)listResponse.StatusCode}");

            var listJson = await listResponse.Content.ReadAsStringAsync();
            var listData = JsonSerializer.Deserialize<JsonElement>(listJson);

            var names = new List<string>();
            if (listData.TryGetProperty("result", out var r) &&
                r.TryGetProperty("collections", out var colls))
            {
                foreach (var c in colls.EnumerateArray())
                {
                    if (c.TryGetProperty("name", out var n) && n.GetString() is { } name)
                        names.Add(name);
                }
            }

            var deleted = 0;
            foreach (var name in names)
            {
                var deleteResponse = await httpClient.DeleteAsync($"{effectiveUrl}/collections/{Uri.EscapeDataString(name)}");
                if (deleteResponse.IsSuccessStatusCode)
                {
                    deleted++;
                    logger.LogInformation("Deleted Qdrant collection {Name} directly", name);
                }
                else
                {
                    logger.LogWarning("Qdrant direct delete of {Name} returned {Status}", name, deleteResponse.StatusCode);
                }
            }

            return (true, deleted, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Direct Qdrant clear failed");
            return (false, 0, ex.Message);
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes}B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1}K";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1}M";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F1}G";
    }
}
