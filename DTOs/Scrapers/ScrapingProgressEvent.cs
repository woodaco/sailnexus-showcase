using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Detailed progress event for scraper visibility.
/// Matches the Python DetailedProgressEvent structure for end-to-end communication.
/// </summary>
public class ScrapingProgressEvent
{
    // Identifiers
    [JsonPropertyName("runId")]
    public int RunId { get; set; }

    [JsonPropertyName("scraperId")]
    public int ScraperId { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Phase information - ELIMINATES "unknown" status
    [JsonPropertyName("phase")]
    public string Phase { get; set; } = "unknown";

    [JsonPropertyName("subPhase")]
    public string? SubPhase { get; set; }

    [JsonPropertyName("phaseDisplayName")]
    public string? PhaseDisplayName { get; set; }

    [JsonPropertyName("subPhaseDisplayName")]
    public string? SubPhaseDisplayName { get; set; }

    // Progress metrics
    [JsonPropertyName("progressPercentage")]
    public int ProgressPercentage { get; set; }

    [JsonPropertyName("phaseProgress")]
    public int PhaseProgress { get; set; }

    // Item counts
    [JsonPropertyName("itemsFound")]
    public int ItemsFound { get; set; }

    [JsonPropertyName("itemsProcessed")]
    public int ItemsProcessed { get; set; }

    [JsonPropertyName("itemsSuccessful")]
    public int ItemsSuccessful { get; set; }

    [JsonPropertyName("itemsFailed")]
    public int ItemsFailed { get; set; }

    // Current activity - provides real-time visibility
    [JsonPropertyName("currentUrl")]
    public string? CurrentUrl { get; set; }

    [JsonPropertyName("currentAction")]
    public string? CurrentAction { get; set; }

    [JsonPropertyName("currentElement")]
    public string? CurrentElement { get; set; }

    // Timing (in milliseconds)
    [JsonPropertyName("phaseElapsedMs")]
    public long PhaseElapsedMs { get; set; }

    [JsonPropertyName("estimatedRemainingMs")]
    public long? EstimatedRemainingMs { get; set; }

    [JsonPropertyName("totalElapsedMs")]
    public long TotalElapsedMs { get; set; }

    // Quality metrics
    [JsonPropertyName("averageQualityScore")]
    public double AverageQualityScore { get; set; }

    [JsonPropertyName("extractionConfidence")]
    public double ExtractionConfidence { get; set; }

    // Resource usage
    [JsonPropertyName("pagesLoaded")]
    public int PagesLoaded { get; set; }

    [JsonPropertyName("bytesDownloaded")]
    public long BytesDownloaded { get; set; }

    [JsonPropertyName("requestsMade")]
    public int RequestsMade { get; set; }

    [JsonPropertyName("errorsEncountered")]
    public int ErrorsEncountered { get; set; }

    // Complex nested data
    [JsonPropertyName("browserState")]
    public BrowserStateDto? BrowserState { get; set; }

    [JsonPropertyName("discoveryStats")]
    public DiscoveryStatsDto? DiscoveryStats { get; set; }

    /// <summary>
    /// Creates a ScrapingProgressEvent from a progress dictionary received from Python.
    /// Handles JsonElement values that come from System.Text.Json deserialization.
    /// </summary>
    public static ScrapingProgressEvent FromDictionary(int runId, Dictionary<string, object>? progress)
    {
        var evt = new ScrapingProgressEvent
        {
            RunId = runId,
            Timestamp = DateTime.UtcNow
        };

        if (progress == null) return evt;

        // Parse basic fields
        if (progress.TryGetValue("scraper_id", out var scraperId))
            evt.ScraperId = GetInt32(scraperId);

        // Phase info
        if (progress.TryGetValue("phase", out var phase))
            evt.Phase = GetString(phase) ?? "unknown";
        if (progress.TryGetValue("sub_phase", out var subPhase))
            evt.SubPhase = GetString(subPhase);
        if (progress.TryGetValue("phase_display_name", out var phaseDisplay))
            evt.PhaseDisplayName = GetString(phaseDisplay);
        if (progress.TryGetValue("sub_phase_display_name", out var subPhaseDisplay))
            evt.SubPhaseDisplayName = GetString(subPhaseDisplay);

        // Progress
        if (progress.TryGetValue("progress_percentage", out var pct))
            evt.ProgressPercentage = GetInt32(pct);
        if (progress.TryGetValue("phase_progress", out var phasePct))
            evt.PhaseProgress = GetInt32(phasePct);

        // Items
        if (progress.TryGetValue("items_found", out var found))
            evt.ItemsFound = GetInt32(found);
        if (progress.TryGetValue("items_processed", out var processed))
            evt.ItemsProcessed = GetInt32(processed);
        if (progress.TryGetValue("items_successful", out var successful))
            evt.ItemsSuccessful = GetInt32(successful);
        if (progress.TryGetValue("items_failed", out var failed))
            evt.ItemsFailed = GetInt32(failed);

        // Current activity
        if (progress.TryGetValue("current_url", out var url))
            evt.CurrentUrl = GetString(url);
        if (progress.TryGetValue("current_action", out var action))
            evt.CurrentAction = GetString(action);
        if (progress.TryGetValue("current_element", out var element))
            evt.CurrentElement = GetString(element);

        // Timing
        if (progress.TryGetValue("phase_elapsed_ms", out var phaseElapsed))
            evt.PhaseElapsedMs = GetInt64(phaseElapsed);
        if (progress.TryGetValue("estimated_remaining_ms", out var remaining))
            evt.EstimatedRemainingMs = GetNullableInt64(remaining);
        if (progress.TryGetValue("total_elapsed_ms", out var totalElapsed))
            evt.TotalElapsedMs = GetInt64(totalElapsed);

        // Quality
        if (progress.TryGetValue("average_quality_score", out var quality))
            evt.AverageQualityScore = GetDouble(quality);
        if (progress.TryGetValue("extraction_confidence", out var confidence))
            evt.ExtractionConfidence = GetDouble(confidence);

        // Resources
        if (progress.TryGetValue("pages_loaded", out var pages))
            evt.PagesLoaded = GetInt32(pages);
        if (progress.TryGetValue("bytes_downloaded", out var bytes))
            evt.BytesDownloaded = GetInt64(bytes);
        if (progress.TryGetValue("requests_made", out var requests))
            evt.RequestsMade = GetInt32(requests);
        if (progress.TryGetValue("errors_encountered", out var errors))
            evt.ErrorsEncountered = GetInt32(errors);

        return evt;
    }

    #region JsonElement Helper Methods

    private static string? GetString(object? value)
    {
        if (value == null) return null;
        if (value is JsonElement je)
        {
            return je.ValueKind == JsonValueKind.Null ? null : je.ToString();
        }
        return value.ToString();
    }

    private static int GetInt32(object? value)
    {
        if (value == null) return 0;
        if (value is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Number => je.GetInt32(),
                JsonValueKind.String when int.TryParse(je.GetString(), out var i) => i,
                _ => 0
            };
        }
        return Convert.ToInt32(value);
    }

    private static long GetInt64(object? value)
    {
        if (value == null) return 0;
        if (value is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Number => je.GetInt64(),
                JsonValueKind.String when long.TryParse(je.GetString(), out var l) => l,
                _ => 0
            };
        }
        return Convert.ToInt64(value);
    }

    private static long? GetNullableInt64(object? value)
    {
        if (value == null) return null;
        if (value is JsonElement je)
        {
            if (je.ValueKind == JsonValueKind.Null) return null;
            return je.ValueKind switch
            {
                JsonValueKind.Number => je.GetInt64(),
                JsonValueKind.String when long.TryParse(je.GetString(), out var l) => l,
                _ => null
            };
        }
        return Convert.ToInt64(value);
    }

    private static double GetDouble(object? value)
    {
        if (value == null) return 0.0;
        if (value is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Number => je.GetDouble(),
                JsonValueKind.String when double.TryParse(je.GetString(), out var d) => d,
                _ => 0.0
            };
        }
        return Convert.ToDouble(value);
    }

    #endregion
}

/// <summary>
/// Browser state information for detailed visibility
/// </summary>
public class BrowserStateDto
{
    [JsonPropertyName("currentUrl")]
    public string? CurrentUrl { get; set; }

    [JsonPropertyName("pageTitle")]
    public string? PageTitle { get; set; }

    [JsonPropertyName("isLoading")]
    public bool IsLoading { get; set; }

    [JsonPropertyName("hasPopups")]
    public bool HasPopups { get; set; }

    [JsonPropertyName("cookiesAccepted")]
    public bool CookiesAccepted { get; set; }

    [JsonPropertyName("scrollPosition")]
    public int ScrollPosition { get; set; }

    [JsonPropertyName("pageHeight")]
    public int PageHeight { get; set; }
}

/// <summary>
/// Discovery statistics for URL exploration
/// </summary>
public class DiscoveryStatsDto
{
    [JsonPropertyName("totalUrlsDiscovered")]
    public int TotalUrlsDiscovered { get; set; }

    [JsonPropertyName("sailboatUrlsIdentified")]
    public int SailboatUrlsIdentified { get; set; }

    [JsonPropertyName("listingPagesFound")]
    public int ListingPagesFound { get; set; }

    [JsonPropertyName("detailPagesFound")]
    public int DetailPagesFound { get; set; }

    [JsonPropertyName("duplicatesAvoided")]
    public int DuplicatesAvoided { get; set; }

    [JsonPropertyName("urlsProcessed")]
    public int UrlsProcessed { get; set; }

    [JsonPropertyName("urlsRemaining")]
    public int UrlsRemaining { get; set; }

    [JsonPropertyName("currentDepth")]
    public int CurrentDepth { get; set; }

    [JsonPropertyName("maxDepth")]
    public int MaxDepth { get; set; }
}
