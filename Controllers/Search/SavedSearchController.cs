using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Search;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services;
using SailNexus.Services.Alerts;
using System.Security.Claims;
using System.Text.Json;

namespace SailNexus.Controllers.Search;

/// <summary>
/// Controller for managing saved searches and their alert integration.
/// Alerts are represented as <see cref="AlertSubscription"/> rows of kind
/// <see cref="AlertSubscriptionKind.SavedSearchWatch"/>, linked back to the
/// saved search via <c>CriteriaJson.savedSearchId</c>.
/// </summary>
[ApiController]
[Route("api/saved-searches")]
[Authorize]
public class SavedSearchController : ApiControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly IBoatListingSearchManager _listingSearch;
    private readonly ILogger<SavedSearchController> _logger;

    public SavedSearchController(
        SailboatNexusContext context,
        IUserService userService,
        IBoatListingSearchManager listingSearch,
        ILogger<SavedSearchController> logger)
    {
        _context = context;
        _userService = userService;
        _listingSearch = listingSearch;
        _logger = logger;
    }

    private async Task<int> GetUserIdAsync(CancellationToken cancellationToken)
    {
        var aspNetUserId = GetCurrentUserId() ?? "";
        return await _userService.GetUserIdAsync(aspNetUserId, cancellationToken);
    }

    private static string BuildLinkedCriteriaJson(int savedSearchId) =>
        CriteriaSerializer.Serialize(new SavedSearchWatchCriteria
        {
            SavedSearchId = savedSearchId,
            TriggerOnNewListing = true,
            TriggerOnUpdatedListing = true,
            TriggerOnPriceChange = false
        });

    private Task<AlertSubscription?> FindLinkedSubscriptionAsync(int userId, int savedSearchId, CancellationToken cancellationToken, bool includeInactive = false)
    {
        var criteriaJson = BuildLinkedCriteriaJson(savedSearchId);
        var query = includeInactive
            ? _context.AlertSubscriptions.IgnoreQueryFilters()
            : _context.AlertSubscriptions.AsQueryable();
        return query.FirstOrDefaultAsync(s =>
            s.UserId == userId
            && s.Kind == AlertSubscriptionKind.SavedSearchWatch
            && s.CriteriaJson == criteriaJson, cancellationToken);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<SavedSearchSummaryDto>>>> GetSavedSearches(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var searches = await _context.SavedSearches
                .Where(s => s.UserId == userId && s.IsActive)
                .OrderByDescending(s => s.CreatedDate)
                .ToListAsync(cancellationToken);

            // Resolve linked AlertSubscriptions in a single query by CriteriaJson membership.
            var linkedJsons = searches.Select(s => BuildLinkedCriteriaJson(s.Id)).ToList();
            var subs = await _context.AlertSubscriptions
                .Where(a => a.UserId == userId
                    && a.Kind == AlertSubscriptionKind.SavedSearchWatch
                    && linkedJsons.Contains(a.CriteriaJson))
                .ToListAsync(cancellationToken);
            var subByJson = subs.ToDictionary(a => a.CriteriaJson, a => a);

            var dtos = searches.Select(s =>
            {
                subByJson.TryGetValue(BuildLinkedCriteriaJson(s.Id), out var sub);
                return new SavedSearchSummaryDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    SearchType = s.SearchType,
                    SearchCriteria = s.SearchCriteria,
                    CreatedDate = s.CreatedDate,
                    LastRunDate = s.LastRunDate,
                    ResultCount = s.ResultCount,
                    AlertEnabled = sub != null && sub.IsActive,
                    AlertFrequency = null, // frequency now lives in NotificationPreferences
                    AlertId = sub?.Id,
                    Make = s.Make,
                    Model = s.Model,
                    MinLength = s.MinLength,
                    MaxLength = s.MaxLength,
                    MinYear = s.MinYear,
                    MaxYear = s.MaxYear,
                    MinPrice = s.MinPrice,
                    MaxPrice = s.MaxPrice,
                    Location = s.Location
                };
            }).ToList();

            return Ok(ApiResponse<PagedResult<SavedSearchSummaryDto>>.Ok(dtos.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting saved searches");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get saved searches", "INTERNAL_ERROR"));
        }
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<SavedSearchSummaryDto>>> CreateSavedSearch(
        [FromBody] CreateSavedSearchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = new SailNexus.Models.Listings.SavedSearch
            {
                Name = string.IsNullOrWhiteSpace(request.Name) ? "Untitled Search" : request.Name,
                UserId = userId,
                SearchType = string.IsNullOrWhiteSpace(request.SearchType) ? "listings" : request.SearchType,
                CreatedDate = DateTime.UtcNow,
                IsActive = true,
            };
            ApplyCriteria(search, request);
            _context.SavedSearches.Add(search);
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(ApiResponse<SavedSearchSummaryDto>.Ok(
                BuildSummaryDto(search, alertEnabled: search.NotificationEnabled, alertId: null)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating saved search");
            return StatusCode(500, ApiResponse<SavedSearchSummaryDto>.InternalError("Failed to create saved search"));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<SavedSearchSummaryDto>>> UpdateSavedSearch(
        int id,
        [FromBody] CreateSavedSearchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = await _context.SavedSearches
                .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);
            if (search == null) return NotFound(ApiResponse<SavedSearchSummaryDto>.NotFound($"Saved search {id} not found."));
            ApplyCriteria(search, request);
            await _context.SaveChangesAsync(cancellationToken);

            // Reconcile the linked AlertSubscription with NotificationEnabled.
            // Without this, toggling the modal's notifications switch only flips
            // SavedSearch.NotificationEnabled, leaving the AlertSubscription
            // untouched — and the response's AlertEnabled is computed from the
            // subscription, not the column, so the dashboard's alerts-on /
            // alerts-off indicator never updates.
            var sub = await FindLinkedSubscriptionAsync(userId, search.Id, cancellationToken, includeInactive: true);
            if (request.NotificationEnabled)
            {
                if (sub == null)
                {
                    sub = new AlertSubscription
                    {
                        UserId = userId,
                        Kind = AlertSubscriptionKind.SavedSearchWatch,
                        Name = $"New results: {search.Name}",
                        CriteriaJson = BuildLinkedCriteriaJson(search.Id),
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    };
                    _context.AlertSubscriptions.Add(sub);
                }
                else if (!sub.IsActive)
                {
                    sub.IsActive = true;
                    sub.UpdatedAt = DateTime.UtcNow;
                }
                await _context.SaveChangesAsync(cancellationToken);
            }
            else if (sub != null && sub.IsActive)
            {
                sub.IsActive = false;
                sub.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }

            return Ok(ApiResponse<SavedSearchSummaryDto>.Ok(
                BuildSummaryDto(search, alertEnabled: sub != null && sub.IsActive, alertId: sub?.Id)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating saved search {Id}", id);
            return StatusCode(500, ApiResponse<SavedSearchSummaryDto>.InternalError("Failed to update saved search"));
        }
    }

    /// <summary>
    /// Maps every field of a <see cref="CreateSavedSearchRequest"/> onto a
    /// <see cref="SailNexus.Models.Listings.SavedSearch"/>. Persists the
    /// full <see cref="BoatListingSearchRequest"/> (or
    /// <see cref="BoatModelSearchCriteria"/>) as JSON in
    /// <see cref="SailNexus.Models.Listings.SavedSearch.SearchCriteria"/>
    /// so that nothing is lost on round-trip — fields not represented as
    /// columns (Features[], lat/lon, bbox, etc.) are recovered from JSON
    /// on read. Single-column fields (Make, HullMaterial, RigType) take
    /// the first list element so the legacy column-based controllers
    /// (run, list, alerting) still see a value.
    /// </summary>
    private static void ApplyCriteria(SailNexus.Models.Listings.SavedSearch search, CreateSavedSearchRequest request)
    {
        if (request.SearchCriteria != null)
        {
            var crit = request.SearchCriteria;
            search.Make = crit.Makes?.FirstOrDefault();
            search.Model = crit.Model;
            search.MinPrice = crit.MinPrice;
            search.MaxPrice = crit.MaxPrice;
            search.MinLength = crit.MinLength;
            search.MaxLength = crit.MaxLength;
            search.MinYear = crit.MinYear;
            search.MaxYear = crit.MaxYear;
            search.HullMaterial = crit.HullMaterials?.FirstOrDefault();
            search.HullConfiguration = crit.RigTypes?.FirstOrDefault();
            search.MinBluewaterRating = crit.MinBlueWaterRating;
            search.OnlyBluewaterCapable = crit.BluewaterOnly ?? false;
            search.Keywords = crit.Query;
            search.MaxDistanceFromLocation = crit.MaxDistance;
            var locParts = new[] { crit.City, crit.State, crit.Country }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToArray();
            search.Location = locParts.Length > 0 ? string.Join(", ", locParts) : null;
            search.SearchCriteria = System.Text.Json.JsonSerializer.Serialize(crit, s_camelCaseJsonOptions);
        }
        else if (request.BoatModelCriteria != null)
        {
            search.SearchCriteria = System.Text.Json.JsonSerializer.Serialize(request.BoatModelCriteria, s_camelCaseJsonOptions);
        }

        if (!string.IsNullOrWhiteSpace(request.Name)) search.Name = request.Name;
        search.SearchType = string.IsNullOrWhiteSpace(request.SearchType) ? "listings" : request.SearchType;
        search.NotificationEnabled = request.NotificationEnabled;
        search.EnableAlerts = request.NotificationEnabled;
        if (request.AlertFrequency.HasValue) search.AlertFrequency = request.AlertFrequency.Value;
    }

    /// <summary>
    /// Builds the response DTO for a saved-search row. Includes both the
    /// flat column projections (legacy listing UI) and the deserialized
    /// JSON criteria so the frontend can re-hydrate the full
    /// <see cref="BoatListingSearchRequest"/> on edit.
    /// </summary>
    private static SavedSearchSummaryDto BuildSummaryDto(
        SailNexus.Models.Listings.SavedSearch search,
        bool alertEnabled,
        int? alertId)
    {
        return new SavedSearchSummaryDto
        {
            Id = search.Id,
            Name = search.Name,
            SearchType = search.SearchType,
            SearchCriteria = search.SearchCriteria,
            CreatedDate = search.CreatedDate,
            LastRunDate = search.LastRunDate,
            ResultCount = search.ResultCount,
            AlertEnabled = alertEnabled,
            AlertFrequency = null,
            AlertId = alertId,
            Make = search.Make,
            Model = search.Model,
            MinLength = search.MinLength,
            MaxLength = search.MaxLength,
            MinYear = search.MinYear,
            MaxYear = search.MaxYear,
            MinPrice = search.MinPrice,
            MaxPrice = search.MaxPrice,
            Location = search.Location,
        };
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<SavedSearchSummaryDto>>> GetSavedSearch(int id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = await _context.SavedSearches
                .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

            if (search == null)
                return NotFound(ApiResponse<SavedSearchSummaryDto>.NotFound($"Saved search {id} not found."));

            var sub = await FindLinkedSubscriptionAsync(userId, search.Id, cancellationToken);

            return Ok(ApiResponse<SavedSearchSummaryDto>.Ok(new SavedSearchSummaryDto
            {
                Id = search.Id,
                Name = search.Name,
                SearchType = search.SearchType,
                SearchCriteria = search.SearchCriteria,
                CreatedDate = search.CreatedDate,
                LastRunDate = search.LastRunDate,
                ResultCount = search.ResultCount,
                AlertEnabled = sub != null && sub.IsActive,
                AlertFrequency = null,
                AlertId = sub?.Id
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting saved search {SearchId}", id);
            return StatusCode(500, ApiResponse<SavedSearchSummaryDto>.InternalError("Failed to get saved search"));
        }
    }

    /// <summary>
    /// Delete a saved search (soft delete). Also soft-deletes any linked
    /// <see cref="AlertSubscription"/> so history is retained for audit.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteSavedSearch(int id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = await _context.SavedSearches
                .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

            if (search == null)
                return NotFound();

            var sub = await FindLinkedSubscriptionAsync(userId, search.Id, cancellationToken);
            if (sub != null && sub.IsActive)
            {
                sub.IsActive = false;
                sub.DeletedAt = DateTime.UtcNow;
                sub.UpdatedAt = DateTime.UtcNow;
            }

            search.IsActive = false; // Soft delete
            await _context.SaveChangesAsync(cancellationToken);

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting saved search {SearchId}", id);
            return StatusCode(500, "Failed to delete saved search");
        }
    }

    /// <summary>
    /// Enable or disable alerts for a saved search. Creates or reactivates an
    /// <see cref="AlertSubscription"/> of kind <see cref="AlertSubscriptionKind.SavedSearchWatch"/>.
    /// </summary>
    [HttpPost("{id}/alerts")]
    public async Task<ActionResult<ApiResponse<ToggleAlertResponse>>> ToggleSavedSearchAlert(int id, [FromBody] ToggleAlertRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = await _context.SavedSearches
                .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

            if (search == null)
                return NotFound(ApiResponse<ToggleAlertResponse>.NotFound($"Saved search {id} not found."));

            // Look up any existing (active or soft-deleted) linked subscription so we can reactivate.
            var sub = await FindLinkedSubscriptionAsync(userId, search.Id, cancellationToken, includeInactive: true);

            if (request.Enabled && sub == null)
            {
                // Create linked subscription.
                sub = new AlertSubscription
                {
                    UserId = userId,
                    Kind = AlertSubscriptionKind.SavedSearchWatch,
                    Name = $"New results: {search.Name}",
                    CriteriaJson = BuildLinkedCriteriaJson(search.Id),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _context.AlertSubscriptions.Add(sub);
                search.EnableAlerts = true;

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("User {UserId} enabled alerts for saved search {SearchId}", userId, id);

                return Ok(ApiResponse<ToggleAlertResponse>.Ok(new ToggleAlertResponse
                {
                    Success = true,
                    AlertEnabled = true,
                    AlertId = sub.Id,
                    Message = $"Alerts enabled for \"{search.Name}\". You'll be notified when new results match."
                }));
            }
            else if (!request.Enabled && sub != null && sub.IsActive)
            {
                // Soft-disable — keep the row so history and prefs stick when re-enabled.
                sub.IsActive = false;
                sub.UpdatedAt = DateTime.UtcNow;
                search.EnableAlerts = false;

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("User {UserId} disabled alerts for saved search {SearchId}", userId, id);

                return Ok(ApiResponse<ToggleAlertResponse>.Ok(new ToggleAlertResponse
                {
                    Success = true,
                    AlertEnabled = false,
                    AlertId = sub.Id,
                    Message = "Alerts disabled for this saved search."
                }));
            }
            else if (request.Enabled && sub != null && !sub.IsActive)
            {
                // Reactivate.
                sub.IsActive = true;
                sub.DeletedAt = null;
                sub.UpdatedAt = DateTime.UtcNow;
                search.EnableAlerts = true;

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("User {UserId} re-enabled alerts for saved search {SearchId}", userId, id);

                return Ok(ApiResponse<ToggleAlertResponse>.Ok(new ToggleAlertResponse
                {
                    Success = true,
                    AlertEnabled = true,
                    AlertId = sub.Id,
                    Message = $"Alerts re-enabled for \"{search.Name}\"."
                }));
            }

            return Ok(ApiResponse<ToggleAlertResponse>.Ok(new ToggleAlertResponse
            {
                Success = true,
                AlertEnabled = sub?.IsActive ?? false,
                AlertId = sub?.Id,
                Message = "No changes made."
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling alerts for saved search {SearchId}", id);
            return StatusCode(500, ApiResponse<ToggleAlertResponse>.InternalError("Failed to toggle alerts"));
        }
    }

    /// <summary>
    /// Update the alert delivery frequency for the saved search. Persists into the
    /// user's <see cref="NotificationPreferences"/> per-Kind override map, keyed by
    /// <see cref="AlertSubscriptionKind.SavedSearchWatch"/>. The same frequency
    /// surfaces from <c>GET /api/notifications/preferences</c>.
    /// </summary>
    [HttpPatch("{id}/alerts/frequency")]
    public async Task<ActionResult<ApiResponse<UpdateAlertFrequencyResultDto>>> UpdateAlertFrequency(int id, [FromBody] UpdateFrequencyRequest request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Frequency))
            return BadRequest(ApiResponse<UpdateAlertFrequencyResultDto>.ValidationError("frequency is required"));

        if (!TryParseFrequency(request.Frequency, out var digest))
            return BadRequest(ApiResponse<UpdateAlertFrequencyResultDto>.ValidationError(
                $"Unknown frequency '{request.Frequency}'. Valid: immediate, hourly, daily, weekly."));

        var userId = await GetUserIdAsync(cancellationToken);
        var sub = await FindLinkedSubscriptionAsync(userId, id, cancellationToken);
        if (sub == null)
            return NotFound(ApiResponse<UpdateAlertFrequencyResultDto>.NotFound("Saved search or alert not found"));

        var prefs = await _context.NotificationPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        var inserting = prefs is null;
        prefs ??= new NotificationPreferences
        {
            UserId = userId,
            TimeZone = "UTC",
            GlobalJson = "{}",
            PerKindJson = "{}",
            QuietHoursBehavior = QuietHoursBehavior.Suppress,
        };

        var perKind = ParsePerKindMap(prefs.PerKindJson);
        var key = ((byte)AlertSubscriptionKind.SavedSearchWatch).ToString();
        if (!perKind.TryGetValue(key, out var block) || block is null)
        {
            block = new PreferenceBlock();
            perKind[key] = block;
        }
        block.Channels ??= new ChannelsBlock();
        block.Channels.Email ??= new EmailChannelBlock();
        block.Channels.Email.DigestMode = digest;
        block.Channels.Push ??= new PushChannelBlock();
        block.Channels.Push.DigestMode = digest;

        prefs.PerKindJson = JsonSerializer.Serialize(perKind, PerKindJsonOpts);
        prefs.UpdatedAt = DateTime.UtcNow;

        if (inserting)
        {
            _context.NotificationPreferences.Add(prefs);
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated SavedSearchWatch alert frequency to {Frequency} for user {UserId} saved search {SearchId}",
            digest, userId, id);

        return Ok(ApiResponse<UpdateAlertFrequencyResultDto>.Ok(new UpdateAlertFrequencyResultDto(request.Frequency)));
    }

    private static readonly JsonSerializerOptions PerKindJsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    // SearchCriteria is round-tripped through the SvelteKit frontend, which
    // expects camelCase (BoatListingSearchRequest.makes, minPrice, …). Without
    // this options object the default System.Text.Json serializer emits
    // PascalCase, the frontend's JSON.parse leaves the wrong-case keys, and
    // every saved search comes back with an empty filter set on read.
    private static readonly JsonSerializerOptions s_camelCaseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private static Dictionary<string, PreferenceBlock> ParsePerKindMap(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, PreferenceBlock>();
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, PreferenceBlock>>(json, PerKindJsonOpts)
                ?? new Dictionary<string, PreferenceBlock>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, PreferenceBlock>();
        }
    }

    private static bool TryParseFrequency(string raw, out DigestFrequency frequency)
    {
        switch (raw.Trim().ToLowerInvariant())
        {
            case "immediate":
            case "instant":
                frequency = DigestFrequency.Instant;
                return true;
            case "hourly":
                frequency = DigestFrequency.Hourly;
                return true;
            case "daily":
                frequency = DigestFrequency.Daily;
                return true;
            case "weekly":
                frequency = DigestFrequency.Weekly;
                return true;
            default:
                frequency = DigestFrequency.Instant;
                return false;
        }
    }

    /// <summary>
    /// Run a saved search by re-hydrating the full <see cref="BoatListingSearchRequest"/>
    /// from <c>SavedSearch.SearchCriteria</c> JSON and dispatching to the
    /// canonical <see cref="IBoatListingSearchManager.GetBoatsAsync"/> so a
    /// "Re-run" produces byte-identical results to a direct search at create
    /// time. The flat columns (Make, MinPrice, ...) are a fallback for legacy
    /// rows persisted before W6-2 — they only feed the request when the JSON
    /// blob is empty or unparseable.
    /// </summary>
    [HttpPost("{id}/run")]
    public async Task<ActionResult<ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>>> RunSavedSearch(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await GetUserIdAsync(cancellationToken);
            var search = await _context.SavedSearches
                .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

            if (search == null)
                return NotFound();

            search.LastRunDate = DateTime.UtcNow;

            var request = BuildSearchRequest(search, page, pageSize);

            var result = await _listingSearch.GetBoatsAsync(request, cancellationToken);
            search.ResultCount = result.TotalCount;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(ApiResponse<PagedResult<DTOs.Boats.BoatListingDto>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running saved search {SearchId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to run saved search", "INTERNAL_ERROR"));
        }
    }

    /// <summary>
    /// Hydrate the search request used by <see cref="RunSavedSearch"/>. The
    /// JSON blob is the source of truth (it captures every field the user
    /// originally submitted, including Features[], lat/lon, bbox, multi-select
    /// makes/materials/etc); the flat columns are a fallback for legacy
    /// rows that pre-date the JSON column.
    /// </summary>
    private static BoatListingSearchRequest BuildSearchRequest(
        SailNexus.Models.Listings.SavedSearch search,
        int page,
        int pageSize)
    {
        BoatListingSearchRequest? fromJson = null;
        if (!string.IsNullOrWhiteSpace(search.SearchCriteria))
        {
            try
            {
                fromJson = JsonSerializer.Deserialize<BoatListingSearchRequest>(
                    search.SearchCriteria, s_camelCaseJsonOptions);
            }
            catch (JsonException)
            {
                fromJson = null;
            }
        }

        var request = fromJson ?? new BoatListingSearchRequest
        {
            Makes = !string.IsNullOrEmpty(search.Make) ? new List<string> { search.Make } : null,
            Model = search.Model,
            MinPrice = search.MinPrice,
            MaxPrice = search.MaxPrice,
            MinLength = search.MinLength,
            MaxLength = search.MaxLength,
            MinYear = search.MinYear,
            MaxYear = search.MaxYear,
            HullMaterials = !string.IsNullOrEmpty(search.HullMaterial)
                ? new List<string> { search.HullMaterial }
                : null,
            RigTypes = !string.IsNullOrEmpty(search.HullConfiguration)
                ? new List<string> { search.HullConfiguration }
                : null,
            MinBlueWaterRating = search.MinBluewaterRating,
            BluewaterOnly = search.OnlyBluewaterCapable,
            Query = search.Keywords,
            MaxDistance = search.MaxDistanceFromLocation,
        };

        // Page/pageSize always come from the query string — the JSON blob's
        // saved-at-creation-time pagination is meaningless for a fresh run.
        request.Page = page;
        request.PageSize = pageSize;
        return request;
    }
}


public class ToggleAlertRequest
{
    public bool Enabled { get; set; }
    public string? Frequency { get; set; }
}

public class ToggleAlertResponse
{
    public bool Success { get; set; }
    public bool AlertEnabled { get; set; }
    public int? AlertId { get; set; }
    public string? Message { get; set; }
}

public class UpdateFrequencyRequest
{
    public string Frequency { get; set; } = "daily";
}

/// <summary>
/// Canonical response DTO for <see cref="SavedSearchController.UpdateAlertFrequency"/>.
/// Replaces the previous bespoke <c>UpdateFrequencyResponse</c> so the
/// endpoint's success body rides the same <see cref="ApiResponse{T}"/>
/// envelope contract as the rest of the API (T-W6-8 / T-0677).
/// </summary>
public sealed record UpdateAlertFrequencyResultDto(string Frequency);
