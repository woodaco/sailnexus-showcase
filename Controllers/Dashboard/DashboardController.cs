using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Search;
using SailNexus.Managers.Abstract;
using System.Security.Claims;

namespace SailNexus.Controllers.Dashboard;

// W10-10: This controller is user-facing (every endpoint is gated by the
// authenticated user ID, no admin data). It was previously misclassified
// under Controllers/Admin/. Moved here so the folder layout reflects who
// the audience is. Route stays at /api/dashboard for SPA compatibility.
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ApiControllerBase
{
    private readonly IDashboardManager _dashboardManager;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(
        IDashboardManager dashboardManager,
        ILogger<DashboardController> logger)
    {
        _dashboardManager = dashboardManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<UserDashboard>>> GetDashboard(CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetRequiredCurrentUserId();
            _logger.LogInformation("Getting dashboard for user {UserId}", userId);

            var dashboard = await _dashboardManager.GetDashboardAsync(userId, cancellationToken);

            _logger.LogInformation("Successfully retrieved dashboard for user {UserId}", userId);
            return Ok(ApiResponse<UserDashboard>.Ok(dashboard));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to dashboard endpoint");
            return Unauthorized(ApiResponse<UserDashboard>.Unauthorized());
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments provided to GetDashboard");
            return BadRequest(ApiResponse<UserDashboard>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting dashboard for user");
            return StatusCode(500, ApiResponse<UserDashboard>.InternalError(
                "An error occurred while loading the dashboard."));
        }
    }

    // Favorites moved to canonical /api/favorites — see FavoritesController.
    // Saved-search CRUD lives on /api/saved-searches (SavedSearchController);
    // the duplicate /api/dashboard/saved-searches endpoints were removed.
    // Search-filter + display preferences live on
    // /api/dashboard/preferences/settings (SettingsPreferencesController);
    // the legacy POST /api/dashboard/preferences was removed.
    // Alert subscriptions are managed via /api/alert-subscriptions
    // (AlertSubscriptionsController).

    [HttpGet("analytics")]
    public async Task<ActionResult<ApiResponse<UserAnalytics>>> GetAnalytics(CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetRequiredCurrentUserId();
            var analytics = await _dashboardManager.GetAnalyticsAsync(userId, cancellationToken);
            return Ok(ApiResponse<UserAnalytics>.Ok(analytics));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to analytics endpoint");
            return Unauthorized(ApiResponse<UserAnalytics>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting analytics for user");
            return StatusCode(500, ApiResponse<UserAnalytics>.InternalError(
                "An error occurred while loading analytics."));
        }
    }

    [HttpGet("recommendations")]
    public async Task<ActionResult<ApiResponse<PagedResult<RecommendationDto>>>> GetRecommendations(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetRequiredCurrentUserId();
            var recommendations = await _dashboardManager.GetPersonalizedRecommendationsAsync(userId, cancellationToken);
            return Ok(ApiResponse<PagedResult<RecommendationDto>>.Ok(recommendations.ToPagedResult(page, pageSize)));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to recommendations endpoint");
            return Unauthorized("User not authenticated");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendations for user");
            return StatusCode(500, "An error occurred while loading recommendations.");
        }
    }


    [HttpGet("recent-views")]
    public async Task<ActionResult<ApiResponse<List<RecentlyViewedBoatDto>>>> GetRecentViews(
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (limit < 1 || limit > 50) limit = 5;

            var userId = GetRequiredCurrentUserId();
            var recentViews = await _dashboardManager.GetRecentViewsAsync(userId, limit, cancellationToken);
            return Ok(ApiResponse<List<RecentlyViewedBoatDto>>.Ok(recentViews));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to recent-views endpoint");
            return Unauthorized(ApiResponse<List<RecentlyViewedBoatDto>>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent views for user");
            return StatusCode(500, ApiResponse<List<RecentlyViewedBoatDto>>.InternalError(
                "An error occurred while loading recently viewed boats."));
        }
    }

    [HttpGet("activity")]
    public async Task<ActionResult<ApiResponse<DashboardActivityResponse>>> GetActivityTimeline(
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (limit < 1 || limit > 50) limit = 10;

            var userId = GetRequiredCurrentUserId();
            var activity = await _dashboardManager.GetActivityTimelineAsync(userId, limit, cancellationToken);
            return Ok(ApiResponse<DashboardActivityResponse>.Ok(activity));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to activity timeline endpoint");
            return Unauthorized(ApiResponse<DashboardActivityResponse>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting activity timeline for user");
            return StatusCode(500, ApiResponse<DashboardActivityResponse>.InternalError(
                "An error occurred while loading the activity timeline."));
        }
    }

}
