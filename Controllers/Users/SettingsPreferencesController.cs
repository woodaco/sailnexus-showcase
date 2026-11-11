using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Models.Common;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Read/write surface for the /app/settings preferences page. Symmetric GET/PUT on
/// <c>/api/dashboard/preferences/settings</c> so the page hydrates from real persisted state
/// instead of hardcoded defaults, and "Save" actually persists (the page previously POSTed a
/// nested payload to the flat search-filter binder, which silently dropped every field).
///
/// Display/notification/search fields that have dedicated <see cref="UserPreferences"/> columns
/// are kept in sync so other subsystems read consistent values; the full nested payload is also
/// stored in <c>UserPreferences.SettingsJson</c> to carry UI-only extras without a column per field.
/// </summary>
[ApiController]
[Route("api/dashboard/preferences/settings")]
[Authorize]
public class SettingsPreferencesController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly ILogger<SettingsPreferencesController> _logger;

    public SettingsPreferencesController(SailboatNexusContext db, ILogger<SettingsPreferencesController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<DashboardUserPreferencesDto>>> Get(CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<DashboardUserPreferencesDto>.Unauthorized());

        var prefs = await _db.UserPreferences
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(p => p.UserId == userId.Value, ct);

        return Ok(ApiResponse<DashboardUserPreferencesDto>.Ok(ToDto(prefs)));
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<DashboardUserPreferencesDto>>> Put(
        [FromBody] DashboardUserPreferencesDto request,
        CancellationToken ct)
    {
        if (request is null)
            return BadRequest(ApiResponse<DashboardUserPreferencesDto>.BadRequest("Request body is required."));

        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<DashboardUserPreferencesDto>.Unauthorized());

        var prefs = await _db.UserPreferences
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(p => p.UserId == userId.Value, ct);

        var inserting = prefs is null;
        prefs ??= new UserPreferences { UserId = userId.Value };

        // Keep the typed columns other subsystems read in sync...
        prefs.PreferredCurrency = Truncate(request.DisplaySettings.Currency, 10) ?? "USD";
        prefs.Theme = Truncate(request.DisplaySettings.Theme, 20) ?? "light";
        prefs.TimeZone = Truncate(request.DisplaySettings.Timezone, 100) ?? "UTC";
        prefs.DefaultSearchRadius = request.DisplaySettings.DefaultSearchRadius;
        prefs.EmailNotifications = request.Notifications.EmailEnabled;
        prefs.PushNotifications = request.Notifications.PushEnabled;
        prefs.AutoSaveSearches = request.SearchDefaults.RememberLastSearch;
        // ...and store the complete payload (incl. UI-only extras) as one blob.
        prefs.SettingsJson = SafeJson.Serialize(request);
        prefs.LastUpdated = DateTime.UtcNow;

        if (inserting) _db.UserPreferences.Add(prefs);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Updated settings preferences for user {UserId} (inserted={Inserted})", userId.Value, inserting);
        return Ok(ApiResponse<DashboardUserPreferencesDto>.Ok(ToDto(prefs)));
    }

    private static DashboardUserPreferencesDto ToDto(UserPreferences? prefs)
    {
        if (prefs is null) return new DashboardUserPreferencesDto();

        // The blob is the source of truth for the settings page once saved...
        if (!string.IsNullOrWhiteSpace(prefs.SettingsJson))
        {
            var fromBlob = SafeJson.TryDeserializeOr<DashboardUserPreferencesDto?>(prefs.SettingsJson, null);
            if (fromBlob is not null) return fromBlob;
        }

        // ...otherwise synthesize defaults from the typed columns so a never-saved user still
        // sees their real currency/theme/timezone/notification state rather than hardcoded values.
        return new DashboardUserPreferencesDto
        {
            DisplaySettings =
            {
                Currency = prefs.PreferredCurrency,
                Theme = prefs.Theme,
                Timezone = prefs.TimeZone,
                DefaultSearchRadius = prefs.DefaultSearchRadius,
            },
            Notifications =
            {
                EmailEnabled = prefs.EmailNotifications,
                PushEnabled = prefs.PushNotifications,
            },
            SearchDefaults = { RememberLastSearch = prefs.AutoSaveSearches },
        };
    }

    private static string? Truncate(string? value, int max)
        => string.IsNullOrEmpty(value) ? value : (value.Length <= max ? value : value[..max]);

    private async Task<int?> ResolveBusinessUserIdAsync(CancellationToken ct)
    {
        var aspNetUserId = GetCurrentUserId();
        if (string.IsNullOrEmpty(aspNetUserId)) return null;
        var user = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, ct);
        return user?.Id;
    }
}
