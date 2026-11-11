using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Boats;
using SailNexus.Models.Listings;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that analyzes boat model images using vision LLM (LLaVA):
/// 1. Classifies images (Exterior, Interior, Sail Plan, Brochure, etc.)
/// 2. Scores image quality (0-100)
/// 3. Generates AI alt text for accessibility
/// 4. Detects focal point for smart thumbnail cropping
/// 5. Auto-sets primary image and reorders by quality
///
/// Delegates shared vision service communication and result processing
/// to ImageAnalysisShared. See also ImageAnalysisJob for listing images.
/// </summary>
public class BoatImageAnalysisJob
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BoatImageAnalysisJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public BoatImageAnalysisJob(
        SailboatNexusContext context,
        IPythonScraperHttpClient pythonClient,
        IConfiguration configuration,
        ILogger<BoatImageAnalysisJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _pythonClient = pythonClient;
        _configuration = configuration;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    // Router owns retry/failover — the Python LlmRouter walks the full
    // worker list before returning a failure, so a Hangfire retry would
    // re-try a request the router has already fully exhausted.
    [AutomaticRetry(Attempts = 0)]
    [Queue("analysis")]
    public async Task AnalyzeBoatImagesAsync(int boatId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(AnalyzeBoatImagesAsync));
            return;
        }

        var enabled = _configuration.GetValue<bool>("ImageAnalysis:Enabled", true);
        if (!enabled)
        {
            _logger.LogDebug("Image analysis is disabled, skipping boat {BoatId}", boatId);
            return;
        }

        _logger.LogInformation("Starting image analysis for boat model {BoatId}", boatId);

        try
        {
            var boat = await _context.Boats
                .Include(b => b.Images)
                .FirstOrDefaultAsync(b => b.Id == boatId);

            if (boat == null)
            {
                _logger.LogWarning("Boat {BoatId} not found, skipping analysis", boatId);
                return;
            }

            var imagesToAnalyze = boat.Images
                .Where(img => !img.IsAnalyzed && img.IsActive)
                .ToList();

            if (!imagesToAnalyze.Any())
            {
                _logger.LogInformation("Boat {BoatId} has no images to analyze", boatId);
                return;
            }

            _logger.LogInformation("Analyzing {ImageCount} images for boat {BoatId} - {Make} {Model}",
                imagesToAnalyze.Count, boatId, boat.Make, boat.Model);

            var imageRequests = imagesToAnalyze.Select(img =>
            {
                var url = img.ContentUrl ?? img.Url;
                return new ImageAnalysisShared.ImageRequest
                {
                    Url = url.StartsWith("/")
                        ? $"{GetBackendBaseUrl()}{url}"
                        : url,
                    ContentHash = img.ContentHash
                };
            }).ToList();

            var analysisResults = await ImageAnalysisShared.CallVisionServiceAsync(
                _pythonClient, _configuration, _logger, boatId, "boat", imageRequests);

            if (analysisResults == null || !analysisResults.Success)
            {
                _logger.LogWarning("Vision analysis failed for boat {BoatId}: {Error}",
                    boatId, analysisResults?.Error ?? "Unknown error");
                return;
            }

            var (successCount, bestPrimaryIndex) = ImageAnalysisShared.ApplyAnalysisResults(
                analysisResults.Results ?? new List<ImageAnalysisShared.ImageAnalysisResult>(),
                imagesToAnalyze,
                (image, result) =>
                {
                    image.ImageType = result.ImageType;
                    image.QualityScore = result.QualityScore;
                    image.AiGeneratedAltText = result.Description;
                    image.IsPrimaryCandidate = result.IsPrimaryCandidate;
                    image.AnalysisConfidence = result.Confidence;
                    image.FocalPointX = result.FocalPointX;
                    image.FocalPointY = result.FocalPointY;
                    image.IsAnalyzed = true;
                    image.AnalyzedDate = DateTime.UtcNow;
                    image.LastUpdatedDate = DateTime.UtcNow;
                });

            var autoSetPrimary = _configuration.GetValue<bool>("ImageAnalysis:AutoSetPrimary", true);
            var autoReorder = _configuration.GetValue<bool>("ImageAnalysis:AutoReorderImages", true);

            if (autoSetPrimary && bestPrimaryIndex.HasValue)
            {
                SetPrimaryImage(boat, imagesToAnalyze[bestPrimaryIndex.Value]);
            }

            if (autoReorder)
            {
                ImageAnalysisShared.ReorderImagesByQualityAndType(
                    boat.Images.ToList(),
                    img => img.IsActive,
                    img => img.IsPrimary,
                    img => img.ImageType,
                    img => img.QualityScore,
                    (img, order) => img.DisplayOrder = order);
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Image analysis complete for boat {BoatId}: {Success}/{Total} analyzed",
                boatId, successCount, imagesToAnalyze.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing images for boat {BoatId}", boatId);
            throw;
        }
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("analysis")]
    public async Task AnalyzeBatchBoatImagesAsync(List<int> boatIds)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(AnalyzeBatchBoatImagesAsync));
            return;
        }

        _logger.LogInformation("Starting batch boat image analysis for {Count} boats", boatIds.Count);

        var successCount = 0;
        var failCount = 0;

        foreach (var boatId in boatIds)
        {
            try
            {
                await AnalyzeBoatImagesAsync(boatId);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to analyze images for boat {BoatId}", boatId);
                failCount++;
            }
        }

        _logger.LogInformation("Batch boat image analysis completed: {Success} successful, {Failed} failed",
            successCount, failCount);
    }

    private string GetBackendBaseUrl()
    {
        return _configuration.GetValue<string>("Urls:Backend", "http://localhost:5000");
    }

    private void SetPrimaryImage(Boat boat, BoatImage newPrimary)
    {
        foreach (var img in boat.Images.Where(i => i.IsPrimary))
        {
            img.IsPrimary = false;
        }

        newPrimary.IsPrimary = true;
        newPrimary.DisplayOrder = 0;

        _logger.LogInformation("Set primary image for boat {BoatId}: {ImageId} (type: {Type}, quality: {Quality})",
            boat.Id, newPrimary.Id, newPrimary.ImageType, newPrimary.QualityScore);
    }
}
