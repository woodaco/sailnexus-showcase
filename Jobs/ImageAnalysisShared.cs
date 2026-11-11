using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Shared DTOs and utilities for image analysis jobs.
/// Used by both ImageAnalysisJob (BoatListing images) and BoatImageAnalysisJob (Boat model images).
/// </summary>
public static class ImageAnalysisShared
{
    /// <summary>
    /// Image type priority for auto-ordering (lower = higher priority)
    /// </summary>
    public static readonly Dictionary<string, int> ImageTypePriority = new()
    {
        ["Exterior"] = 1,
        ["Cockpit"] = 2,
        ["Salon"] = 3,
        ["Cabin"] = 4,
        ["Galley"] = 5,
        ["Head"] = 6,
        ["Engine"] = 7,
        ["Sails"] = 8,
        ["Details"] = 9,
        ["Unknown"] = 10
    };

    /// <summary>
    /// Call the Python vision service for batch image analysis
    /// </summary>
    public static async Task<BatchAnalysisResponse?> CallVisionServiceAsync(
        IPythonScraperHttpClient pythonClient,
        IConfiguration configuration,
        ILogger logger,
        int entityId,
        string entityLabel,
        List<ImageRequest> images)
    {
        try
        {
            var timeout = configuration.GetValue<int>("ImageAnalysis:TimeoutSeconds", 60);

            using var client = pythonClient.CreateClient(TimeSpan.FromSeconds(timeout * images.Count));

            var request = new
            {
                listing_id = entityId,
                images = images
            };

            // Build an HttpRequestMessage so we can attach the router
            // envelope headers (capability, priority, deadline). Without
            // these, the Python router defaults to TextGeneration + Batch
            // and could land the vision request on a text-only worker.
            var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                pythonClient.BuildUrl("/api/v1/vision/analyze-listing-images"))
            {
                Content = JsonContent.Create(request),
            };
            httpRequest.Headers.TryAddWithoutValidation("X-Llm-Capability", "Vision");
            httpRequest.Headers.TryAddWithoutValidation("X-Llm-Priority", "Batch");
            httpRequest.Headers.TryAddWithoutValidation(
                "X-Llm-Deadline-Ms",
                (timeout * images.Count * 1000).ToString());

            var response = await client.SendAsync(httpRequest);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                logger.LogError("Vision service returned {StatusCode}: {Error}",
                    response.StatusCode, errorContent);
                return new BatchAnalysisResponse { Success = false, Error = $"HTTP {response.StatusCode}" };
            }

            return await response.Content.ReadFromJsonAsync<BatchAnalysisResponse>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (TaskCanceledException)
        {
            logger.LogError("Vision service request timed out for {EntityLabel} {EntityId}", entityLabel, entityId);
            return new BatchAnalysisResponse { Success = false, Error = "Request timeout" };
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Failed to connect to vision service for {EntityLabel} {EntityId}", entityLabel, entityId);
            return new BatchAnalysisResponse { Success = false, Error = ex.Message };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Vision service call failed for {EntityLabel} {EntityId}", entityLabel, entityId);
            return new BatchAnalysisResponse { Success = false, Error = ex.Message };
        }
    }

    /// <summary>
    /// Apply analysis results to images using the provided accessor functions.
    /// Returns (successCount, bestPrimaryIndex).
    /// </summary>
    public static (int successCount, int? bestPrimaryIndex) ApplyAnalysisResults<TImage>(
        List<ImageAnalysisResult> results,
        List<TImage> imagesToAnalyze,
        Action<TImage, ImageAnalysisResult> applyResult)
    {
        int successCount = 0;
        int? bestPrimaryIndex = null;
        int bestPrimaryScore = -1;

        foreach (var result in results)
        {
            if (!result.Success) continue;

            var image = imagesToAnalyze.ElementAtOrDefault(result.Index);
            if (image == null) continue;

            applyResult(image, result);

            if (result.IsPrimaryCandidate && result.QualityScore > bestPrimaryScore)
            {
                bestPrimaryScore = result.QualityScore;
                bestPrimaryIndex = result.Index;
            }

            successCount++;
        }

        return (successCount, bestPrimaryIndex);
    }

    /// <summary>
    /// Reorder images by quality score and image type priority.
    /// TImage must have IsPrimary, IsActive, ImageType, QualityScore, DisplayOrder properties.
    /// </summary>
    public static void ReorderImagesByQualityAndType<TImage>(
        List<TImage> images,
        Func<TImage, bool> isActive,
        Func<TImage, bool> isPrimary,
        Func<TImage, string?> getImageType,
        Func<TImage, int?> getQualityScore,
        Action<TImage, int> setDisplayOrder)
    {
        var orderedImages = images
            .Where(img => isActive(img))
            .OrderBy(img => isPrimary(img) ? 0 : 1)
            .ThenBy(img => ImageTypePriority.GetValueOrDefault(getImageType(img) ?? "Unknown", 10))
            .ThenByDescending(img => getQualityScore(img) ?? 0)
            .ToList();

        for (int i = 0; i < orderedImages.Count; i++)
        {
            setDisplayOrder(orderedImages[i], i);
        }
    }

    // Shared DTOs for Python vision service communication

    public class ImageRequest
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("content_hash")]
        public string? ContentHash { get; set; }
    }

    public class BatchAnalysisResponse
    {
        public bool Success { get; set; }
        public int ListingId { get; set; }
        public int TotalImages { get; set; }
        public int AnalyzedCount { get; set; }
        public int FailedCount { get; set; }
        public List<ImageAnalysisResult>? Results { get; set; }
        public int? SuggestedPrimaryIndex { get; set; }
        public int ProcessingTimeMs { get; set; }
        public string? Error { get; set; }
    }

    public class ImageAnalysisResult
    {
        public int Index { get; set; }
        public string? Url { get; set; }
        public string? ContentHash { get; set; }
        public bool Success { get; set; }
        public string? ImageType { get; set; }
        public int QualityScore { get; set; }
        public string? Description { get; set; }
        public bool IsPrimaryCandidate { get; set; }
        public int SuggestedOrder { get; set; }
        public float Confidence { get; set; }
        public float FocalPointX { get; set; } = 0.5f;
        public float FocalPointY { get; set; } = 0.5f;
        public string? Error { get; set; }
    }
}
