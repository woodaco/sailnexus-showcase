using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Admin;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Admin;
using System.Security.Claims;

namespace SailNexus.Controllers.Admin;

[ApiController]
[Route("api/admin/database")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class AdminDatabaseController : ControllerBase
{
    private readonly IAdminDatabaseDiagnosticsManager _diagnostics;
    private readonly IAdminDatabaseResetManager _reset;
    private readonly IAdminDatabaseClearManager _clear;
    private readonly ILogger<AdminDatabaseController> _logger;

    public AdminDatabaseController(
        IAdminDatabaseDiagnosticsManager diagnostics,
        IAdminDatabaseResetManager reset,
        IAdminDatabaseClearManager clear,
        ILogger<AdminDatabaseController> logger)
    {
        _diagnostics = diagnostics;
        _reset = reset;
        _clear = clear;
        _logger = logger;
    }

    // --- helpers ---

    private ActionResult<ApiResponse<T>> DestructiveBlocked<T>(string operation, bool includeHint = false)
    {
        var userEmail = User.FindFirstValue(ClaimTypes.Email);
        _logger.LogWarning(
            "Attempted {Operation} in non-development environment by user {User}",
            operation, userEmail);

        var details = new Dictionary<string, object?>
        {
            ["environment"] = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown",
        };
        if (includeHint)
        {
            details["hint"] = "Set DatabaseAdmin:AllowDestructiveOperations to true in configuration to override (not recommended for production)";
        }

        const string message = "Destructive database operations are not allowed in this environment";
        return StatusCode(403, ApiResponse<T>.Fail(message, "FORBIDDEN", details));
    }

    private ActionResult<ApiResponse<T>> InternalError<T>(string message)
    {
        return StatusCode(500, ApiResponse<T>.InternalError(message));
    }

    // --- endpoints ---

    [HttpGet("environment")]
    [ProducesResponseType(typeof(ApiResponse<EnvironmentInfoDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<EnvironmentInfoDto>), 500)]
    public async Task<ActionResult<ApiResponse<EnvironmentInfoDto>>> GetEnvironmentInfo(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var environmentInfo = await _diagnostics.GetEnvironmentInfoAsync(cancellationToken);
            return Ok(ApiResponse<EnvironmentInfoDto>.Ok(environmentInfo, "Environment info retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get environment info");
            return InternalError<EnvironmentInfoDto>("Failed to get environment info");
        }
    }

    /// <summary>
    /// Reset the entire database - drops and recreates both contexts.
    /// Also clears Redis cache and Python service data (Qdrant, patterns, visited URLs).
    /// </summary>
    [HttpPost("reset-all")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<DatabaseResetResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<DatabaseResetResultDto>>> ResetDatabase(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<DatabaseResetResultDto>("database reset", includeHint: true);
        }

        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "System";
            var userEmail = User.FindFirstValue(ClaimTypes.Email) ?? "system@sailboatnexus.com";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers.UserAgent.ToString();

            var result = await _reset.ResetAllDatabasesAsync(userId, userEmail, ipAddress, userAgent, cancellationToken);
            return Ok(ApiResponse<DatabaseResetResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset database");
            return InternalError<DatabaseResetResultDto>("Failed to reset database");
        }
    }

    /// <summary>
    /// Reset only the main application database (preserve users).
    /// Also clears Redis cache and Python service data (Qdrant, patterns, visited URLs).
    /// </summary>
    [HttpPost("reset-main")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<DatabaseResetResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<DatabaseResetResultDto>>> ResetMainDatabase(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<DatabaseResetResultDto>("main database reset");
        }

        try
        {
            var result = await _reset.ResetMainDatabaseAsync(cancellationToken);
            return Ok(ApiResponse<DatabaseResetResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset main database");
            return InternalError<DatabaseResetResultDto>("Failed to reset main database");
        }
    }

    [HttpPost("reseed-boats")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<BoatReseedResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<BoatReseedResultDto>>> ReseedBoats(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<BoatReseedResultDto>("boat reseed");
        }

        try
        {
            var result = await _reset.ReseedBoatsAsync(cancellationToken);
            return Ok(ApiResponse<BoatReseedResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reseed boats");
            return InternalError<BoatReseedResultDto>("Failed to reseed boats");
        }
    }

    [HttpPost("update-scraper-configs")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<UpdateScraperConfigsResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<UpdateScraperConfigsResultDto>>> UpdateScraperConfigs(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<UpdateScraperConfigsResultDto>("scraper config update", includeHint: true);
        }

        try
        {
            var scrapersCount = await _reset.UpdateScraperConfigsAsync(cancellationToken);
            var dto = new UpdateScraperConfigsResultDto(
                Message: $"Updated {scrapersCount} scraper configurations with complete settings",
                ScrapersUpdated: scrapersCount,
                Timestamp: DateTime.UtcNow);
            return Ok(ApiResponse<UpdateScraperConfigsResultDto>.Ok(dto, dto.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update scraper configurations");
            return InternalError<UpdateScraperConfigsResultDto>("Failed to update scraper configurations");
        }
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<DatabaseStatusDto>), 200)]
    public async Task<ActionResult<ApiResponse<DatabaseStatusDto>>> GetDatabaseStatus(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var status = await _diagnostics.GetDatabaseStatusAsync(cancellationToken);
            return Ok(ApiResponse<DatabaseStatusDto>.Ok(status, "Database status retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get database status");
            return InternalError<DatabaseStatusDto>("Failed to get database status");
        }
    }

    /// <summary>
    /// Clear only the visited URLs in Python service (allows re-scraping).
    /// Requires Python service to be running.
    /// </summary>
    [HttpPost("clear-visited-urls")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<AdminOperationResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<AdminOperationResultDto>>> ClearVisitedUrls(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<AdminOperationResultDto>("clear visited URLs");
        }

        try
        {
            var result = await _clear.ClearVisitedUrlsAsync(cancellationToken);

            if (result.Success)
            {
                var dto = new AdminOperationResultDto(
                    Message: "Visited URLs cleared - scrapers can now re-visit all URLs",
                    Timestamp: result.Timestamp);
                return Ok(ApiResponse<AdminOperationResultDto>.Ok(dto, "Visited URLs cleared"));
            }

            return MapPythonServiceFailure<AdminOperationResultDto>(result.Error, "clear visited URLs");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear visited URLs");
            return InternalError<AdminOperationResultDto>("Failed to clear visited URLs");
        }
    }

    /// <summary>
    /// Clear only Redis cache (ASP.NET and Python service Redis).
    /// Works independently - clears ASP.NET Redis even if Python service is unavailable.
    /// </summary>
    [HttpPost("clear-redis")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<AdminOperationResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<AdminOperationResultDto>>> ClearRedisCache(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<AdminOperationResultDto>("clear Redis cache");
        }

        try
        {
            var result = await _clear.ClearRedisCacheAsync(cancellationToken);
            var dto = new AdminOperationResultDto(
                Message: result.Message,
                Timestamp: result.Timestamp,
                Details: result.Details);

            return result.Success
                ? Ok(ApiResponse<AdminOperationResultDto>.Ok(dto, result.Message))
                : StatusCode(500, ApiResponse<AdminOperationResultDto>.InternalError(result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear Redis cache");
            return InternalError<AdminOperationResultDto>("Failed to clear Redis cache");
        }
    }

    /// <summary>
    /// Clear only Qdrant vector database collections.
    /// Requires Python service to be running.
    /// </summary>
    [HttpPost("clear-qdrant")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<AdminOperationResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<AdminOperationResultDto>>> ClearQdrant(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<AdminOperationResultDto>("clear Qdrant");
        }

        try
        {
            var result = await _clear.ClearQdrantAsync(cancellationToken);

            if (result.Success)
            {
                var dto = new AdminOperationResultDto(
                    Message: "Qdrant vector database cleared (all collections, patterns, visited URLs)",
                    Timestamp: result.Timestamp);
                return Ok(ApiResponse<AdminOperationResultDto>.Ok(dto, "Qdrant cleared"));
            }

            return MapPythonServiceFailure<AdminOperationResultDto>(result.Error, "clear Qdrant");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear Qdrant");
            return InternalError<AdminOperationResultDto>("Failed to clear Qdrant");
        }
    }

    /// <summary>
    /// Clear learned patterns only (keeps visited URLs).
    /// Requires Python service to be running.
    /// </summary>
    [HttpPost("clear-patterns")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<AdminOperationResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<AdminOperationResultDto>>> ClearPatterns(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<AdminOperationResultDto>("clear patterns");
        }

        try
        {
            var result = await _clear.ClearPatternsAsync(cancellationToken);

            if (result.Success)
            {
                var dto = new AdminOperationResultDto(
                    Message: "Learned patterns cleared",
                    Timestamp: result.Timestamp);
                return Ok(ApiResponse<AdminOperationResultDto>.Ok(dto, "Patterns cleared"));
            }

            return MapPythonServiceFailure<AdminOperationResultDto>(result.Error, "clear patterns");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear patterns");
            return InternalError<AdminOperationResultDto>("Failed to clear patterns");
        }
    }

    [HttpPost("clear-analytics")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<ClearResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<ClearResultDto>>> ClearAnalytics(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<ClearResultDto>("clear analytics");
        }

        try
        {
            var result = await _clear.ClearAnalyticsAsync(cancellationToken);
            return Ok(ApiResponse<ClearResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear analytics data");
            return InternalError<ClearResultDto>("Failed to clear analytics data");
        }
    }

    [HttpPost("clear-scraper-data")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<ClearResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<ClearResultDto>>> ClearScraperData(
        CancellationToken cancellationToken = default)
    {
        if (!_diagnostics.IsDestructiveOperationsAllowed())
        {
            return DestructiveBlocked<ClearResultDto>("clear scraper data");
        }

        try
        {
            var result = await _clear.ClearScraperDataAsync(cancellationToken);
            return Ok(ApiResponse<ClearResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear scraper data");
            return InternalError<ClearResultDto>("Failed to clear scraper data");
        }
    }

    /// <summary>
    /// Post-clear verification snapshot. Returns counts from SQL, Redis, and
    /// Qdrant plus an overall <c>isClean</c> flag and human-readable
    /// <c>nonEmptyReasons</c>. The admin UI calls this after every clear
    /// button so "Done" can't lie.
    /// </summary>
    [HttpGet("verify-clean")]
    [ProducesResponseType(typeof(ApiResponse<VerifyCleanResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<VerifyCleanResultDto>>> VerifyClean(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _diagnostics.VerifyCleanAsync(cancellationToken);
            var message = result.IsClean
                ? "All data stores are empty"
                : $"{result.NonEmptyReasons.Count} store(s) not empty";
            return Ok(ApiResponse<VerifyCleanResultDto>.Ok(result, message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "verify-clean failed");
            return InternalError<VerifyCleanResultDto>("verify-clean failed");
        }
    }

    [HttpPost("geocode-listings")]
    [ProducesResponseType(typeof(ApiResponse<GeocodingTriggerResultDto>), 200)]
    public async Task<ActionResult<ApiResponse<GeocodingTriggerResultDto>>> TriggerGeocoding(
        [FromQuery] int batchSize = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _clear.TriggerGeocodingAsync(batchSize, cancellationToken);
            return Ok(ApiResponse<GeocodingTriggerResultDto>.Ok(result, result.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to trigger geocoding");
            return InternalError<GeocodingTriggerResultDto>("Failed to trigger geocoding");
        }
    }

    private ActionResult<ApiResponse<T>> MapPythonServiceFailure<T>(string? error, string operation)
    {
        if (error == "Python service unavailable")
        {
            return StatusCode(503, ApiResponse<T>.ServiceUnavailable(
                $"Cannot {operation}: Python service is not running. Start the Python scraper service first."));
        }

        if (error == "Request timeout")
        {
            return StatusCode(504, ApiResponse<T>.Fail(
                "Request timed out. Python service may be overloaded.",
                errorCode: "GATEWAY_TIMEOUT"));
        }

        return InternalError<T>($"Failed to {operation}");
    }
}
