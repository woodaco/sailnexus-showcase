using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Boats;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Controllers.Boats;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ImagesController : ControllerBase
{
    private readonly IListingImageQueryManager _listingQuery;
    private readonly IListingImageProcessingManager _listingProcessing;
    private readonly IListingImageRetryManager _listingRetry;
    private readonly IListingImageAnalysisManager _listingAnalysis;
    private readonly IContentAddressablePaths _imagePaths;
    private readonly IContentAddressableImageReader _imageReader;
    private readonly IContentAddressableImageDownloader _imageDownloader;
    private readonly IContentAddressableImageAdmin _imageAdmin;
    private readonly IImageRepository _imageRepository;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<ImagesController> _logger;

    public ImagesController(
        IListingImageQueryManager listingQuery,
        IListingImageProcessingManager listingProcessing,
        IListingImageRetryManager listingRetry,
        IListingImageAnalysisManager listingAnalysis,
        IContentAddressablePaths imagePaths,
        IContentAddressableImageReader imageReader,
        IContentAddressableImageDownloader imageDownloader,
        IContentAddressableImageAdmin imageAdmin,
        IImageRepository imageRepository,
        IWebHostEnvironment environment,
        ILogger<ImagesController> logger)
    {
        _listingQuery = listingQuery;
        _listingProcessing = listingProcessing;
        _listingRetry = listingRetry;
        _listingAnalysis = listingAnalysis;
        _imagePaths = imagePaths;
        _imageReader = imageReader;
        _imageDownloader = imageDownloader;
        _imageAdmin = imageAdmin;
        _imageRepository = imageRepository;
        _environment = environment;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet("{contentHash}")]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)] // Cache for 24 hours
    public async Task<IActionResult> GetImageByHash(string contentHash, [FromQuery] string size = "original")
    {
        try
        {
            // Validate content hash format (should be 32 hex characters)
            if (string.IsNullOrEmpty(contentHash) || contentHash.Length != 32 ||
                !contentHash.All(c => char.IsAsciiHexDigit(c)))
            {
                return BadRequest("Invalid content hash format. Expected 32 hex characters.");
            }

            var validSizes = new[] { "thumbnail", "small", "medium", "large", "original" };
            if (!validSizes.Contains(size.ToLowerInvariant()))
            {
                return BadRequest($"Invalid size. Valid options: {string.Join(", ", validSizes)}");
            }

            var (imageBytes, mimeType) = await _imageReader.GetResizedImageAsync(contentHash, size.ToLowerInvariant());

            if (imageBytes == null || string.IsNullOrEmpty(mimeType))
            {
                return NotFound($"Image not found: {contentHash}");
            }

            // Set appropriate cache headers
            Response.Headers["Cache-Control"] = "public, max-age=86400"; // 24 hours
            Response.Headers["ETag"] = $"\"{contentHash}-{size}\"";

            return File(imageBytes, mimeType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error serving image {ContentHash} at size {Size}", contentHash, size);
            return StatusCode(500, "Error serving image");
        }
    }

    [HttpGet("storage/stats")]
    public async Task<ActionResult<ApiResponse<object>>> GetStorageStats()
    {
        try
        {
            var stats = await _imageAdmin.GetStorageStatsAsync();
            return Ok(ApiResponse<object>.Ok(stats, "Storage stats retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting storage stats");
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [AllowAnonymous]
    [HttpGet("listing/{listingId}")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<ActionResult<ApiResponse<object>>> GetListingImages(int listingId)
    {
        try
        {
            var result = await _listingQuery.GetListingImagesAsync(listingId);
            // Explicit CDN-friendly cache header so edges (Cloudflare, etc.)
            // can serve repeat requests for the public listing detail page
            // without round-tripping to origin. 5 min strikes the balance
            // between freshness (new photos appear quickly after enrichment)
            // and bot-traffic absorption.
            Response.Headers["Cache-Control"] = "public, max-age=300, s-maxage=300";
            return Ok(ApiResponse<object>.Ok(result, "Listing images retrieved"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting images for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpPost("listing/{listingId}/process")]
    public async Task<ActionResult<ApiResponse<object>>> ProcessListingImages(int listingId)
    {
        try
        {
            _logger.LogInformation("Processing images for listing {ListingId}", listingId);
            var result = await _listingProcessing.ProcessListingImagesAsync(listingId);
            return Ok(ApiResponse<object>.Ok(result, "Listing images processed"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing images for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [AllowAnonymous]
    [HttpGet("listing/{listingId}/status")]
    public async Task<ActionResult<ApiResponse<object>>> GetImageProcessingStatus(int listingId)
    {
        try
        {
            var result = await _listingQuery.GetImageProcessingStatusAsync(listingId);
            return Ok(ApiResponse<object>.Ok(result, "Image processing status retrieved"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting image processing status for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpPost("bulk-process")]
    public async Task<ActionResult<ApiResponse<object>>> BulkProcessImages([FromBody] BulkProcessImagesRequest request)
    {
        try
        {
            if (request.ListingIds == null || !request.ListingIds.Any())
            {
                return BadRequest(ApiResponse<object>.ValidationError("At least one listing ID is required"));
            }

            var result = await _listingProcessing.BulkProcessImagesAsync(request.ListingIds, request.MaxConcurrent);
            return Ok(ApiResponse<object>.Ok(result, "Bulk image processing completed"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during bulk image processing");
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<object>>> GetImageStats()
    {
        try
        {
            var result = await _listingQuery.GetImageStatsAsync();
            return Ok(ApiResponse<object>.Ok(result, "Image stats retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting image statistics");
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpPost("retry-failed")]
    public async Task<ActionResult<ApiResponse<object>>> RetryFailedImages()
    {
        try
        {
            var result = await _listingRetry.RetryFailedImagesAsync();
            return Ok(ApiResponse<object>.Ok(result, "Retry initiated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrying failed images");
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpPost("listing/{listingId}/retry-failed")]
    public async Task<ActionResult<ApiResponse<object>>> RetryFailedListingImages(int listingId)
    {
        try
        {
            var result = await _listingRetry.RetryFailedListingImagesAsync(listingId);
            return Ok(ApiResponse<object>.Ok(result, "Retry initiated for listing"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrying failed images for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [HttpPost("listing/{listingId}/analyze")]
    public async Task<ActionResult<ApiResponse<object>>> AnalyzeListingImages(int listingId)
    {
        try
        {
            _logger.LogInformation("Triggering image analysis for listing {ListingId}", listingId);
            var result = await _listingAnalysis.AnalyzeAndReorderImagesAsync(listingId);

            if (!result.IsQueued)
            {
                return BadRequest(ApiResponse<object>.Fail("Image analysis could not be queued.", "ANALYSIS_NOT_QUEUED", result));
            }

            return Ok(ApiResponse<object>.Ok(result, "Image analysis queued"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering image analysis for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    [AllowAnonymous]
    [HttpGet("listing/{listingId}/analysis-status")]
    public async Task<ActionResult<ApiResponse<object>>> GetImageAnalysisStatus(int listingId)
    {
        try
        {
            var result = await _listingAnalysis.GetImageAnalysisStatusAsync(listingId);
            return Ok(ApiResponse<object>.Ok(result, "Image analysis status retrieved"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting image analysis status for listing {ListingId}", listingId);
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error"));
        }
    }

    /// <summary>
    /// Proxy endpoint for boat model images. Serves locally stored images or downloads
    /// and caches external images to avoid hotlink blocking.
    /// Uses {boatImageId:int} to avoid conflict with the {contentHash} route (32 hex chars).
    /// </summary>
    [AllowAnonymous]
    [HttpGet("proxy/{boatImageId:int}")]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> ProxyBoatImage(int boatImageId)
    {
        try
        {
            var image = await _imageRepository.GetByIdAsync(boatImageId);
            if (image == null || !image.IsActive)
            {
                return NotFound("Image not found");
            }

            // If already stored via content-hash, serve directly
            if (image.IsStored && !string.IsNullOrEmpty(image.ContentHash))
            {
                var (bytes, mime) = await _imageReader.GetResizedImageAsync(image.ContentHash, "original");
                if (bytes != null && !string.IsNullOrEmpty(mime))
                {
                    Response.Headers["Cache-Control"] = "public, max-age=86400";
                    return File(bytes, mime);
                }
            }

            // Try to serve from local storage
            if (!string.IsNullOrEmpty(image.LocalPath))
            {
                var fullPath = ResolveLocalPath(image.LocalPath);
                if (System.IO.File.Exists(fullPath))
                {
                    var mimeType = GetMimeType(fullPath);
                    var fileBytes = await System.IO.File.ReadAllBytesAsync(fullPath);
                    Response.Headers["Cache-Control"] = "public, max-age=86400";
                    return File(fileBytes, mimeType);
                }
            }

            // No local file — download from external URL and store
            if (!string.IsNullOrEmpty(image.Url) && image.Url.StartsWith("http"))
            {
                var result = await _imageDownloader.DownloadAndStoreAsync(image.Url);
                if (result.Success && !string.IsNullOrEmpty(result.StoragePath))
                {
                    image.ContentHash = result.ContentHash;
                    image.StoragePath = result.StoragePath;
                    image.IsStored = true;
                    image.MimeType = result.MimeType;
                    image.ProcessedDate = DateTime.UtcNow;
                    image.StorageError = null;
                    image.LocalPath = $"wwwroot/images/content/{result.StoragePath}";
                    image.Width = result.Width;
                    image.Height = result.Height;
                    image.SizeInBytes = result.SizeBytes;
                    image.FileFormat = result.FileFormat;
                    image.LastUpdatedDate = DateTime.UtcNow;
                    await _imageRepository.UpdateAsync(image);

                    var fullPath = _imagePaths.GetFullPath(result.StoragePath);
                    if (System.IO.File.Exists(fullPath))
                    {
                        var fileBytes = await System.IO.File.ReadAllBytesAsync(fullPath);
                        Response.Headers["Cache-Control"] = "public, max-age=86400";
                        return File(fileBytes, result.MimeType ?? "image/jpeg");
                    }
                }

                // Download failed — serve a placeholder SVG instead of redirecting to the blocked URL
                _logger.LogWarning("All download tiers failed for boat image {BoatImageId}, serving placeholder", boatImageId);
                return ServeMissingImageSvg(image.AltText ?? "Image unavailable");
            }

            return ServeMissingImageSvg("No image source");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error proxying boat image {BoatImageId}", boatImageId);
            return ServeMissingImageSvg("Error loading image");
        }
    }

    private FileContentResult ServeMissingImageSvg(string text)
    {
        var sanitizedText = System.Security.SecurityElement.Escape(
            text.Length > 40 ? text[..37] + "..." : text);
        var svg = $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="400" height="300" viewBox="0 0 400 300">
              <rect width="400" height="300" fill="#1e293b"/>
              <g transform="translate(200,120)" fill="none" stroke="#475569" stroke-width="2">
                <path d="M-30,20 L0,-40 L30,20 Z" fill="#334155"/>
                <path d="M0,-40 L0,30"/>
                <path d="M-40,20 L40,20" stroke-linecap="round"/>
                <path d="M-45,30 Q0,15 45,30" stroke-linecap="round"/>
              </g>
              <text x="200" y="200" text-anchor="middle" fill="#94a3b8" font-family="system-ui,sans-serif" font-size="14">{sanitizedText}</text>
              <text x="200" y="225" text-anchor="middle" fill="#64748b" font-family="system-ui,sans-serif" font-size="11">Will retry automatically</text>
            </svg>
            """;
        Response.Headers["Cache-Control"] = "public, max-age=300"; // Short cache so retries happen soon
        return File(System.Text.Encoding.UTF8.GetBytes(svg), "image/svg+xml");
    }

    private string ResolveLocalPath(string localPath)
    {
        var normalized = localPath.Replace("\\", "/");

        // wwwroot-based paths: resolve relative to wwwroot
        if (normalized.Contains("wwwroot"))
        {
            var relativePath = normalized.Substring(normalized.IndexOf("wwwroot") + "wwwroot/".Length);
            return Path.Combine(_environment.WebRootPath, relativePath.Replace("/", Path.DirectorySeparatorChar.ToString()));
        }

        // CAS-relative paths (e.g., "ab/cd/hash.jpg"): resolve from content directory
        return Path.Combine(_environment.WebRootPath, "images", "content",
            normalized.Replace("/", Path.DirectorySeparatorChar.ToString()));
    }

    private static string GetMimeType(string filePath) => Path.GetExtension(filePath).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".svg" => "image/svg+xml",
        ".bmp" => "image/bmp",
        _ => "image/jpeg"
    };
}
