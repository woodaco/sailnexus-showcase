using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Managers.Abstract.Images;
using System.Security.Claims;

namespace SailNexus.Controllers.Boats;

[ApiController]
[Route("api/boats")]
[Authorize]
public class BoatsController : ControllerBase
{
    // T-0688 Wave G: narrowed from IBoatsManager / IBoatListingsManager god-interfaces
    // to the six BoatModel* + two BoatListing* slices this controller actually uses.
    private readonly IBoatModelQueryManager _boatModelQuery;
    private readonly IBoatModelCrudManager _boatModelCrud;
    private readonly IBoatModelComparisonManager _boatModelComparison;
    private readonly IBoatModelScrapingManager _boatModelScraping;
    private readonly IBoatModelCoverageManager _boatModelCoverage;
    private readonly IBoatModelFavoritesManager _boatModelFavorites;
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly IBoatListingMarketManager _boatListingMarket;
    private readonly IBoatImageManager _imageManager;
    // T-0688 Wave F: narrowed from the old 10-method IMarketAnalysisManager to
    // the single-method IMarketTrendAnalysisManager — BoatsController only uses
    // GetMarketTrendsAsync (the boat-detail "market trends" card).
    private readonly IMarketTrendAnalysisManager _marketTrendAnalysisManager;
    private readonly ILogger<BoatsController> _logger;

    public BoatsController(
        IBoatModelQueryManager boatModelQuery,
        IBoatModelCrudManager boatModelCrud,
        IBoatModelComparisonManager boatModelComparison,
        IBoatModelScrapingManager boatModelScraping,
        IBoatModelCoverageManager boatModelCoverage,
        IBoatModelFavoritesManager boatModelFavorites,
        IBoatListingSearchManager boatListingSearch,
        IBoatListingMarketManager boatListingMarket,
        IBoatImageManager imageManager,
        IMarketTrendAnalysisManager marketTrendAnalysisManager,
        ILogger<BoatsController> logger)
    {
        _boatModelQuery = boatModelQuery;
        _boatModelCrud = boatModelCrud;
        _boatModelComparison = boatModelComparison;
        _boatModelScraping = boatModelScraping;
        _boatModelCoverage = boatModelCoverage;
        _boatModelFavorites = boatModelFavorites;
        _boatListingSearch = boatListingSearch;
        _boatListingMarket = boatListingMarket;
        _imageManager = imageManager;
        _marketTrendAnalysisManager = marketTrendAnalysisManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatDto>>>> GetBoats(
        [FromQuery] SailNexus.DTOs.Boats.BoatSearchRequest searchRequest,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetBoats called with searchRequest: {@SearchRequest}", searchRequest);

            var result = await _boatModelQuery.GetBoatsAsync(searchRequest, ct);

            _logger.LogDebug("Returning result with {ItemCount} items, TotalCount: {TotalCount}",
                result.Items.Count, result.TotalCount);

            return Ok(ApiResponse<PagedResult<BoatDto>>.Ok(result, $"Retrieved {result.TotalCount} boat models"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boats with search request: {@SearchRequest}", searchRequest);
            return StatusCode(500, ApiResponse<PagedResult<BoatDto>>.InternalError(
                "An error occurred while retrieving boats.",
                new { details = "An internal error occurred." }));
        }
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BoatDto>>> GetBoat(int id, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatModelQuery.GetBoatByIdAsync(id, ct);

            if (boat == null)
            {
                return NotFound(ApiResponse<BoatDto>.NotFound($"Boat model with ID {id} not found."));
            }

            return Ok(ApiResponse<BoatDto>.Ok(boat));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat with ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatDto>.InternalError("An error occurred while retrieving the boat."));
        }
    }

    [HttpGet("by-make-model")]
    public async Task<ActionResult<ApiResponse<BoatDto>>> GetBoatByMakeModel(
        [FromQuery] string make,
        [FromQuery] string model,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(make) || string.IsNullOrWhiteSpace(model))
            {
                return BadRequest(ApiResponse<BoatDto>.ValidationError("Both make and model are required."));
            }

            var boat = await _boatModelQuery.GetBoatByMakeModelAsync(make, model, ct);

            if (boat == null)
            {
                return NotFound(ApiResponse<BoatDto>.NotFound($"Boat model '{make} {model}' not found."));
            }

            return Ok(ApiResponse<BoatDto>.Ok(boat, "Boat retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat by make/model: {Make} {Model}", make, model);
            return StatusCode(500, ApiResponse<BoatDto>.InternalError("An error occurred while retrieving the boat."));
        }
    }

    [HttpGet("{id:int}/listings")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>>> GetBoatListings(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetBoatListings called for boat {BoatId}, page {Page}, pageSize {PageSize}", id, page, pageSize);

            // First verify the boat model exists
            var boat = await _boatModelQuery.GetBoatByIdAsync(id, ct);
            if (boat == null)
            {
                return NotFound(ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.NotFound($"Boat model with ID {id} not found."));
            }

            var result = await _boatListingSearch.GetListingsByBoatIdAsync(id, page, pageSize, ct);

            _logger.LogDebug("Returning {Count} listings for boat {BoatId} ({Make} {Model})",
                result.Items.Count, id, boat.Make, boat.Model);

            return Ok(ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.Ok(result, "Boat listings retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving listings for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.InternalError("An error occurred while retrieving boat listings."));
        }
    }

    [HttpGet("search-listings")]
    public async Task<ActionResult<ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>>> SearchListingsByMakeModel(
        [FromQuery] string make,
        [FromQuery] string model,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool includeFuzzy = true,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(make) || string.IsNullOrWhiteSpace(model))
            {
                return BadRequest(ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.ValidationError("Both make and model are required."));
            }

            _logger.LogDebug("SearchListingsByMakeModel: {Make} {Model}, page {Page}, fuzzy {Fuzzy}",
                make, model, page, includeFuzzy);

            var searchRequest = new BoatListingSearchRequest
            {
                Makes = new List<string> { make },
                Model = model,
                Page = page,
                PageSize = pageSize
            };

            var result = await _boatListingSearch.GetBoatsAsync(searchRequest, ct);

            _logger.LogDebug("Found {Count} of {Total} listings for {Make} {Model}",
                result.Items.Count, result.TotalCount, make, model);

            return Ok(ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.Ok(result, "Listings retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching listings by make/model: {Make} {Model}", make, model);
            return StatusCode(500, ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.InternalError("An error occurred while searching boat listings."));
        }
    }

    [HttpGet("by-make/{make}")]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatDto>>>> GetBoatsByMake(
        string make,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(make))
            {
                return BadRequest(ApiResponse<PagedResult<BoatDto>>.ValidationError("Make is required."));
            }

            var boats = await _boatModelQuery.GetBoatsByMakeAsync(make, ct);
            var paged = boats.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<BoatDto>>.Ok(paged, "Boats retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boats by make: {Make}", make);
            return StatusCode(500, ApiResponse<PagedResult<BoatDto>>.InternalError("An error occurred while retrieving boats by make."));
        }
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatDto>>> CreateBoat([FromBody] CreateBoatRequest request, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatModelCrud.CreateBoatAsync(request, ct);
            return CreatedAtAction(nameof(GetBoat), new { id = boat.Id }, ApiResponse<BoatDto>.Ok(boat, "Boat created successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating boat: {@Request}", request);
            return StatusCode(500, ApiResponse<BoatDto>.InternalError("An error occurred while creating the boat."));
        }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatDto>>> UpdateBoat(int id, [FromBody] UpdateBoatRequest request, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatModelCrud.UpdateBoatAsync(id, request, ct);
            return Ok(ApiResponse<BoatDto>.Ok(boat, "Boat updated successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating boat {BoatId}: {@Request}", id, request);
            return StatusCode(500, ApiResponse<BoatDto>.InternalError("An error occurred while updating the boat."));
        }
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    public async Task<ActionResult> DeleteBoat(int id, CancellationToken ct = default)
    {
        try
        {
            await _boatModelCrud.DeleteBoatAsync(id, ct);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting boat {BoatId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while deleting the boat."));
        }
    }

    [HttpPost("compare")]
    public async Task<ActionResult<ApiResponse<SailNexus.DTOs.Boats.BoatComparisonResult>>> CompareBoats(
        [FromBody] SailNexus.DTOs.Boats.BoatComparisonRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var comparison = await _boatModelComparison.CompareBoatsAsync(request, ct);
            return Ok(ApiResponse<SailNexus.DTOs.Boats.BoatComparisonResult>.Ok(comparison, "Boat comparison completed successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<SailNexus.DTOs.Boats.BoatComparisonResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing boats: {@Request}", request);
            return StatusCode(500, ApiResponse<SailNexus.DTOs.Boats.BoatComparisonResult>.InternalError("An error occurred while comparing boats."));
        }
    }

    [HttpPost("{id:int}/scrape")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScrapingTriggerResponse>>> TriggerBoatSpecsScraping(
        int id,
        [FromBody] BoatSpecsScrapingRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _boatModelScraping.TriggerBoatSpecsScrapingAsync(id, request, ct);
            return Ok(ApiResponse<ScrapingTriggerResponse>.Ok(result, "Boat specs scraping triggered successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ScrapingTriggerResponse>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering boat specs scraping for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<ScrapingTriggerResponse>.InternalError("An error occurred while triggering boat specifications scraping."));
        }
    }

    [HttpPost("bulk-scrape")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BulkScrapingResponse>>> BulkTriggerBoatSpecsScraping(
        [FromBody] BulkBoatSpecsScrapingRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _boatModelScraping.BulkTriggerBoatSpecsScrapingAsync(request, ct);
            return Ok(ApiResponse<BulkScrapingResponse>.Ok(result, "Bulk scraping triggered successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BulkScrapingResponse>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering bulk boat specs scraping");
            return StatusCode(500, ApiResponse<BulkScrapingResponse>.InternalError("An error occurred while triggering bulk boat specifications scraping."));
        }
    }

    [HttpGet("coverage")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatDataCoverageStats>>> GetBoatDataCoverage(CancellationToken ct = default)
    {
        try
        {
            var coverage = await _boatModelCoverage.GetBoatDataCoverageAsync(ct);
            return Ok(ApiResponse<BoatDataCoverageStats>.Ok(coverage, "Coverage statistics retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat data coverage statistics");
            return StatusCode(500, ApiResponse<BoatDataCoverageStats>.InternalError("An error occurred while retrieving boat data coverage."));
        }
    }

    [HttpGet("filter-options")]
    public async Task<ActionResult<ApiResponse<FilterOptionsDto>>> GetFilterOptions(CancellationToken ct = default)
    {
        try
        {
            var filterOptions = await _boatModelQuery.GetFilterOptionsAsync(ct);
            return Ok(ApiResponse<FilterOptionsDto>.Ok(filterOptions, "Filter options retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat filter options");
            return StatusCode(500, ApiResponse<FilterOptionsDto>.InternalError("An error occurred while retrieving filter options."));
        }
    }

    // Boat Image Endpoints

    [HttpGet("{id:int}/images")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatImageDto>>>> GetBoatImages(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var images = await _imageManager.GetBoatImagesAsync(id);
            var paged = images.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<BoatImageDto>>.Ok(paged, "Boat images retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving images for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<PagedResult<BoatImageDto>>.InternalError("An error occurred while retrieving boat images."));
        }
    }

    [HttpPost("{id:int}/images")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult> UploadBoatImages(int id, List<IFormFile> files, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Admin";
            await _imageManager.UploadBoatImagesAsync(id, files, userId);
            return Ok(ApiResponse<object>.Ok(new { }, $"Successfully uploaded {files.Count} images for boat {id}"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading images for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while uploading boat images.", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id:int}/images/url")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatImageDto>>> CreateBoatImageFromUrl(
        int id,
        [FromBody] CreateBoatImageRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var image = await _imageManager.CreateBoatImageAsync(
                id,
                request.Url,
                request.AltText,
                request.ImageType,
                request.DisplayOrder ?? 0);
            return Ok(ApiResponse<BoatImageDto>.Ok(image, "Boat image created successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatImageDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating boat image for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatImageDto>.InternalError("An error occurred while creating boat image."));
        }
    }

    [HttpPut("{boatId}/images/{imageId}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatImageDto>>> UpdateBoatImage(
        int boatId,
        int imageId,
        [FromBody] UpdateBoatImageRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var image = await _imageManager.UpdateBoatImageAsync(
                imageId,
                request.AltText,
                request.ImageType,
                request.DisplayOrder,
                request.IsPrimary);
            return Ok(ApiResponse<BoatImageDto>.Ok(image, "Boat image updated successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatImageDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating boat image {ImageId} for boat {BoatId}", imageId, boatId);
            return StatusCode(500, ApiResponse<BoatImageDto>.InternalError("An error occurred while updating boat image."));
        }
    }

    [HttpDelete("{boatId}/images/{imageId}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult> DeleteBoatImage(int boatId, int imageId, CancellationToken ct = default)
    {
        try
        {
            var result = await _imageManager.DeleteBoatImageAsync(imageId);
            if (!result)
            {
                return NotFound(ApiResponse<object>.NotFound($"Image {imageId} not found for boat {boatId}"));
            }
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting boat image {ImageId} for boat {BoatId}", imageId, boatId);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while deleting boat image.", "INTERNAL_ERROR"));
        }
    }

    [HttpPut("{id:int}/images/{imageId:int}/set-primary")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult> SetPrimaryBoatImage(int id, int imageId, CancellationToken ct = default)
    {
        try
        {
            var result = await _imageManager.SetPrimaryBoatImageAsync(id, imageId);
            if (!result)
            {
                return NotFound(ApiResponse<object>.NotFound($"Image {imageId} not found for boat {id}"));
            }
            return Ok(ApiResponse<object>.Ok(new { }, $"Image {imageId} set as primary for boat {id}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting primary image {ImageId} for boat {BoatId}", imageId, id);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while setting primary boat image.", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id:int}/images/process")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult> ProcessBoatImages(int id, CancellationToken ct = default)
    {
        try
        {
            var processedCount = await _imageManager.ProcessBoatImagesAsync(id);
            return Ok(ApiResponse<object>.Ok(new { }, $"Processed {processedCount} images for boat {id}"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing images for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while processing boat images.", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id:int}/images/analyze")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ImageAnalysisJobResponse>>> AnalyzeBoatImages(int id, CancellationToken ct = default)
    {
        try
        {
            var response = await _imageManager.AnalyzeBoatModelImagesAsync(id);
            return Ok(ApiResponse<ImageAnalysisJobResponse>.Ok(response, "Image analysis triggered successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ImageAnalysisJobResponse>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering image analysis for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<ImageAnalysisJobResponse>.InternalError("An error occurred while triggering boat image analysis."));
        }
    }

    [HttpPost("market-analysis")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<MarketAnalysisResult>>> GetMarketAnalysis(
        [FromBody] MarketAnalysisRequest request,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Getting market analysis for year range {MinYear}-{MaxYear}",
                request.MinYear, request.MaxYear);

            // Market analysis from boat listings manager
            var marketAnalysis = await _boatListingMarket.GetMarketAnalysisAsync(request, ct);

            // Create market analysis response with real data
            var result = new MarketAnalysisResult
            {
                TotalListings = marketAnalysis.TotalListings,
                AveragePrice = marketAnalysis.AveragePrice,
                MedianPrice = marketAnalysis.MedianPrice,
                MinPrice = marketAnalysis.MinPrice,
                MaxPrice = marketAnalysis.MaxPrice,
                AverageAge = marketAnalysis.AverageAge,
                AveragePricePerFoot = marketAnalysis.AveragePricePerFoot,
                TopMakes = marketAnalysis.TopMakes,
                PriceDistribution = marketAnalysis.PriceDistribution,
                LocationDistribution = marketAnalysis.LocationDistribution,
                LengthDistribution = marketAnalysis.LengthDistribution,
                YearDistribution = marketAnalysis.YearDistribution,
                AverageLength = marketAnalysis.AverageLength,
                MedianLength = marketAnalysis.MedianLength,
                AverageBeam = marketAnalysis.AverageBeam,
                AverageDraft = marketAnalysis.AverageDraft,
                AnalysisScope = marketAnalysis.AnalysisScope,
                AnalysisDate = marketAnalysis.AnalysisDate
            };

            return Ok(ApiResponse<MarketAnalysisResult>.Ok(result, "Market analysis retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market analysis");
            return StatusCode(500, ApiResponse<MarketAnalysisResult>.InternalError("An error occurred while getting market analysis."));
        }
    }


    [HttpGet("price-trends")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<PagedResult<PriceTrendPointDto>>>> GetPriceTrends(
        [FromQuery] string? make,
        [FromQuery] string? model,
        [FromQuery] string? lengthRange,
        [FromQuery] string? timeRange,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 500,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Getting price trends for make: {Make}, model: {Model}, timeRange: {TimeRange}",
                make, model, timeRange);

            // Calculate days from time range
            var days = GetDaysFromTimeRange(timeRange ?? "6M");

            // Get market trends from market analysis manager with optional segment filtering
            var segment = !string.IsNullOrEmpty(make) && !string.IsNullOrEmpty(model)
                ? $"{make} {model}"
                : make;

            var marketTrends = await _marketTrendAnalysisManager.GetMarketTrendsAsync(days, segment);

            // Transform trend data to the canonical envelope. PriceTrendPointDto
            // replaces the legacy anonymous {date, price} object so the response
            // can ride ApiResponse<PagedResult<T>> like every other list endpoint
            // in this controller family (T-0677).
            var points = marketTrends.TrendData
                .Select(td => new PriceTrendPointDto(td.Date.ToString("yyyy-MM-dd"), (int)td.Value));

            var paged = points.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<PriceTrendPointDto>>.Ok(paged, "Price trends retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting price trends");
            return StatusCode(500, ApiResponse<PagedResult<PriceTrendPointDto>>.InternalError("An error occurred while getting price trends."));
        }
    }


    [HttpPost("{id:int}/favorite")]
    [Authorize]
    public async Task<ActionResult> AddBoatToFavorites(int id, [FromBody] string? notes = null, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Fail("User ID not found.", "UNAUTHORIZED"));
            }

            await _boatModelFavorites.AddToFavoritesAsync(id, userId, notes, ct);
            return Ok(ApiResponse<object>.Ok(new { success = true, message = "Boat model added to favorites successfully." }, "Boat model added to favorites successfully."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding boat model {BoatId} to favorites", id);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while adding boat to favorites.", "INTERNAL_ERROR"));
        }
    }

    [HttpDelete("{id:int}/favorite")]
    [Authorize]
    public async Task<ActionResult> RemoveBoatFromFavorites(int id, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Fail("User ID not found.", "UNAUTHORIZED"));
            }

            await _boatModelFavorites.RemoveFromFavoritesAsync(id, userId, ct);
            return Ok(ApiResponse<object>.Ok(new { success = true, message = "Boat model removed from favorites successfully." }, "Boat model removed from favorites successfully."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing boat model {BoatId} from favorites", id);
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while removing boat from favorites.", "INTERNAL_ERROR"));
        }
    }

    // GET favorites moved to canonical /api/favorites/models — see FavoritesController.


    private static int GetDaysFromTimeRange(string timeRange)
    {
        return timeRange switch
        {
            "1M" => 30,
            "3M" => 90,
            "6M" => 180,
            "1Y" => 365,
            "ALL" => 1095, // 3 years for all
            _ => 180
        };
    }
}
