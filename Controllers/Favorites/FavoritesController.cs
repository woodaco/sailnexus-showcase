using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Hubs;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract;
using SailNexus.Services;
using SailNexus.Services.Users;
using System.Security.Claims;

namespace SailNexus.Controllers.Favorites;

/// <summary>
/// Single home for the favorites concept. Previously the codebase had two
/// overlapping owners — <c>FavoritesController</c> (paged favorites for the
/// dashboard) and <c>BoatListingsController.Favorites.cs</c> (per-listing
/// mutate/status, alert lifecycle). T-0687 collapsed those into this one
/// controller, keeping every existing URL byte-for-byte. The class-level
/// route is <c>api/favorites</c> for the dashboard-side paged endpoints;
/// the per-listing mutation endpoints use absolute (leading-slash) routes
/// so they still serve their original <c>/api/listings/{id}/favorite*</c>
/// and <c>/api/listings/favorites/*</c> URLs without an alias hop.
/// </summary>
[ApiController]
[Route("api/favorites")]
[Authorize]
public class FavoritesController : ApiControllerBase
{
    private readonly IDashboardManager _dashboardManager;
    // T-0688 Wave G: narrowed from IBoatsManager / IBoatListingsManager god-interfaces.
    private readonly SailNexus.Managers.Abstract.Boats.IBoatModelFavoritesManager _boatModelFavorites;
    private readonly SailNexus.Managers.Abstract.Boats.IBoatListingFavoritesManager _boatListingFavorites;
    private readonly SailNexus.Managers.Abstract.Boats.IBoatListingFavoriteAlertsManager _boatListingFavoriteAlerts;
    private readonly IUserService _userService;
    private readonly IHubContext<NotificationHub> _notificationHub;
    private readonly ILogger<FavoritesController> _logger;

    public FavoritesController(
        IDashboardManager dashboardManager,
        SailNexus.Managers.Abstract.Boats.IBoatModelFavoritesManager boatModelFavorites,
        SailNexus.Managers.Abstract.Boats.IBoatListingFavoritesManager boatListingFavorites,
        SailNexus.Managers.Abstract.Boats.IBoatListingFavoriteAlertsManager boatListingFavoriteAlerts,
        IUserService userService,
        IHubContext<NotificationHub> notificationHub,
        ILogger<FavoritesController> logger)
    {
        _dashboardManager = dashboardManager;
        _boatModelFavorites = boatModelFavorites;
        _boatListingFavorites = boatListingFavorites;
        _boatListingFavoriteAlerts = boatListingFavoriteAlerts;
        _userService = userService;
        _notificationHub = notificationHub;
        _logger = logger;
    }

    /// <summary>
    /// Broadcast a cross-tab favorite sync event (W6-5) to every connection
    /// the user has open on /notificationHub. The payload mirrors the same
    /// (boatListingId, action) shape on every kind of mutation (add /
    /// remove / status). The frontend's favoritesStore reconciles by id; we
    /// don't carry the full favorite payload — tabs that need the latest
    /// rich data refetch via favoritesStore.invalidate() + load().
    /// </summary>
    private Task BroadcastFavoriteUpdatedAsync(string aspNetUserId, int boatListingId, string action, CancellationToken ct)
    {
        return _notificationHub.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Notification.FavoriteUpdated, new
            {
                boatListingId,
                action,
                updatedAt = DateTime.UtcNow,
            }, ct);
    }

    // ---------------------------------------------------------------------
    // Dashboard-side endpoints (kept from the original FavoritesController)
    // ---------------------------------------------------------------------

    /// <summary>
    /// Get the authenticated user's favorited boat listings (paged).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<FavoriteBoatDto>>>> GetFavoriteListings(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        try
        {
            var userId = GetRequiredCurrentUserId();
            var result = await _dashboardManager.GetFavoritesAsync(userId, page, pageSize);
            return Ok(ApiResponse<PagedResult<FavoriteBoatDto>>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to favorites endpoint");
            return Unauthorized("User not authenticated");
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments provided to GetFavoriteListings");
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error loading favorite listings (page {Page}, pageSize {PageSize})", page, pageSize);
            return StatusCode(500, new { error = "An error occurred while loading favorites." });
        }
    }

    /// <summary>
    /// Get the authenticated user's favorited boat models (specifications).
    /// </summary>
    [HttpGet("models")]
    public async Task<ActionResult<ApiResponse<PagedResult<FavoriteBoatModelDto>>>> GetFavoriteBoatModels(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        try
        {
            var userId = GetRequiredCurrentUserId();
            var result = await _boatModelFavorites.GetFavoriteBoatsAsync(userId, page, pageSize, ct);
            return Ok(ApiResponse<PagedResult<FavoriteBoatModelDto>>.Ok(result, "Favorite boats retrieved successfully"));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<object>.Fail("User ID not found.", "UNAUTHORIZED"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting favorite boat models");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while getting favorite boats.", "INTERNAL_ERROR"));
        }
    }

    // ---------------------------------------------------------------------
    // Per-listing favorite mutation (absorbed from BoatListings.Favorites.cs)
    // Routes use absolute paths so they serve their original /api/listings/...
    // URLs unchanged.
    // ---------------------------------------------------------------------

    [HttpPost("/api/listings/{id:int}/favorite")]
    public async Task<ActionResult<ApiResponse<FavoriteMutationResult>>> AddToFavorites(int id, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<FavoriteMutationResult>.Unauthorized("User ID not found."));
            }

            // Enable request buffering to safely read body multiple times
            Request.EnableBuffering();

            // Read body manually to handle null/empty gracefully
            string? notes = null;
            if (Request.ContentLength > 0)
            {
                using var reader = new StreamReader(Request.Body);
                var body = await reader.ReadToEndAsync();
                if (!string.IsNullOrWhiteSpace(body) && body != "null")
                {
                    notes = body.Trim().Trim('"');
                }
            }

            await _boatListingFavorites.AddToFavoritesAsync(id, userId, notes, ct);
            await BroadcastFavoriteUpdatedAsync(userId, id, "added", ct);
            return Ok(ApiResponse<FavoriteMutationResult>.Ok(
                new FavoriteMutationResult(true, "Boat listing added to favorites successfully."),
                "Boat listing added to favorites successfully."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<FavoriteMutationResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding boat {BoatId} to favorites", id);
            return StatusCode(500, ApiResponse<FavoriteMutationResult>.InternalError("An error occurred while adding boat to favorites."));
        }
    }

    [HttpDelete("/api/listings/{id:int}/favorite")]
    public async Task<ActionResult<ApiResponse<FavoriteMutationResult>>> RemoveFromFavorites(int id, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<FavoriteMutationResult>.Unauthorized("User ID not found."));
            }

            Request.EnableBuffering();

            await _boatListingFavorites.RemoveFromFavoritesAsync(id, userId, ct);
            await BroadcastFavoriteUpdatedAsync(userId, id, "removed", ct);
            return Ok(ApiResponse<FavoriteMutationResult>.Ok(
                new FavoriteMutationResult(true, "Boat listing removed from favorites successfully."),
                "Boat listing removed from favorites successfully."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<FavoriteMutationResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing boat {BoatId} from favorites", id);
            return StatusCode(500, ApiResponse<FavoriteMutationResult>.InternalError("An error occurred while removing boat from favorites."));
        }
    }

    [HttpPatch("/api/listings/{id:int}/favorite/status")]
    public async Task<ActionResult<ApiResponse<FavoriteStatusResult>>> UpdateFavoriteStatus(int id, [FromBody] UpdateFavoriteStatusRequest request, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<FavoriteStatusResult>.Unauthorized("User ID not found."));
            }

            Request.EnableBuffering();

            if (!Enum.IsDefined(typeof(Models.Listings.InterestStatus), request.Status))
            {
                return BadRequest(ApiResponse<FavoriteStatusResult>.ValidationError($"Invalid interest status: {request.Status}"));
            }

            var status = (Models.Listings.InterestStatus)request.Status;
            var updated = await _boatListingFavorites.UpdateFavoriteStatusAsync(id, userId, status, ct);
            if (updated is null)
            {
                return NotFound(ApiResponse<FavoriteStatusResult>.NotFound("Favorite not found for this user and listing."));
            }

            await BroadcastFavoriteUpdatedAsync(userId, id, "status", ct);
            return Ok(ApiResponse<FavoriteStatusResult>.Ok(
                new FavoriteStatusResult(
                    Success: true,
                    Status: (int)updated.Status,
                    StatusName: updated.Status.ToString(),
                    StatusChangedAt: updated.StatusChangedAt),
                "Favorite status updated successfully."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<FavoriteStatusResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating favorite status for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<FavoriteStatusResult>.InternalError("An error occurred while updating the favorite status."));
        }
    }

    [HttpGet("/api/listings/favorites")]
    public async Task<ActionResult<ApiResponse<PagedResult<FavoriteWithAlertDto>>>> GetFavoritesWithAlerts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId))
                return Unauthorized(ApiResponse<PagedResult<FavoriteWithAlertDto>>.Unauthorized("User ID not found."));

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var favorites = await _boatListingFavoriteAlerts.GetFavoritesWithAlertsAsync(userId, ct);
            var paged = favorites.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<FavoriteWithAlertDto>>.Ok(paged, "Favorites retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user favorites");
            return StatusCode(500, ApiResponse<PagedResult<FavoriteWithAlertDto>>.InternalError("An error occurred while getting favorites."));
        }
    }

    [HttpPost("/api/listings/favorites/{favoriteId:int}/alert")]
    public async Task<ActionResult<ApiResponse<FavoriteAlertResponse>>> CreateFavoriteAlert(int favoriteId, CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId))
                return Unauthorized(ApiResponse<FavoriteAlertResponse>.Unauthorized("User ID not found."));

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var result = await _boatListingFavoriteAlerts.CreateFavoriteAlertAsync(userId, favoriteId, ct);

            if (!result.Success)
            {
                if (result.Message?.Contains("not found") == true)
                    return NotFound(ApiResponse<FavoriteAlertResponse>.NotFound(result.Message));
                return BadRequest(ApiResponse<FavoriteAlertResponse>.ValidationError(result.Message ?? "Failed to create alert."));
            }

            return Ok(ApiResponse<FavoriteAlertResponse>.Ok(result, "Favorite alert created successfully."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating favorite alert for favorite {FavoriteId}", favoriteId);
            return StatusCode(500, ApiResponse<FavoriteAlertResponse>.InternalError("An error occurred while creating the alert."));
        }
    }

    [HttpDelete("/api/listings/favorites/{favoriteId:int}/alert")]
    public async Task<ActionResult> DeleteFavoriteAlert(int favoriteId, CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId))
                return Unauthorized(ApiResponse<object>.Unauthorized("User ID not found."));

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var success = await _boatListingFavoriteAlerts.DeleteFavoriteAlertAsync(userId, favoriteId, ct);

            if (!success)
                return NotFound(ApiResponse<object>.NotFound("Favorite or alert not found."));

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting favorite alert for favorite {FavoriteId}", favoriteId);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while deleting the alert."));
        }
    }

    /// <summary>
    /// Create alerts for all user's favorites that match boats similar to them.
    /// PRO+ SUBSCRIPTION REQUIRED - Creates a SimilarToFavorites alert type.
    /// </summary>
    [HttpPost("/api/listings/favorites/alerts/similar")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<FavoriteAlertResponse>>> CreateAllFavoritesAlert(
        [FromBody] AllFavoritesAlertRequest? request = null,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId))
                return Unauthorized(ApiResponse<FavoriteAlertResponse>.Unauthorized("User ID not found."));

            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var result = await _boatListingFavoriteAlerts.CreateSimilarToFavoritesAlertAsync(
                userId,
                request?.SimilarityThreshold ?? 0.7m);

            if (!result.Success)
                return BadRequest(ApiResponse<FavoriteAlertResponse>.ValidationError(result.Message ?? "Failed to create alert."));

            return Ok(ApiResponse<FavoriteAlertResponse>.Ok(result, "Similar-to-favorites alert created successfully."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating similar-to-favorites alert");
            return StatusCode(500, ApiResponse<FavoriteAlertResponse>.InternalError("An error occurred while creating the alert."));
        }
    }

    /// <summary>
    /// Body for <c>PATCH /api/listings/{id}/favorite/status</c>.
    /// </summary>
    public record UpdateFavoriteStatusRequest(int Status);

    /// <summary>
    /// Result envelope for favorite mutation endpoints
    /// (POST/DELETE <c>/api/listings/{id}/favorite</c>) — replaces the legacy
    /// anonymous <c>{ success, message }</c> body so the response can ride the
    /// canonical <see cref="ApiResponse{T}"/> envelope (T-0677).
    /// </summary>
    public sealed record FavoriteMutationResult(bool Success, string Message);

    /// <summary>
    /// Result envelope for the PATCH favorite-status endpoint — replaces the
    /// legacy anonymous body. Status is the integer
    /// <see cref="Models.Listings.InterestStatus"/> value; StatusName is the
    /// enum's string form for human-readable logging.
    /// </summary>
    public sealed record FavoriteStatusResult(
        bool Success,
        int Status,
        string StatusName,
        DateTime? StatusChangedAt);
}
