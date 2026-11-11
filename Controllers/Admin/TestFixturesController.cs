using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Auth;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Atlas;
using SailNexus.Models.Configuration;
using SailNexus.Models.Listings;
using SailNexus.Services.Alerts;
using SailNexus.Services.Atlas;
using SailNexus.Services.Testing;
using SailNexus.Services.Users;
using SailNexus.Testing.Contracts;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// E2E test-fixtures HTTP surface. Lets the test process trigger a
/// reset+seed against a real backend container without holding any DB
/// or DI handles itself. Designed exclusively for the
/// <c>Tests/SailNexus.Tests.E2E</c> suite running against a Docker
/// stack (or a local Testing-env backend).
///
/// <para>
/// THREE INDEPENDENT GATES protect every endpoint:
/// </para>
/// <list type="number">
///   <item>
///     X-API-Key authentication (<see cref="PolicyNames.ApiKeyScheme"/>)
///     — same scheme Python uses for callbacks; only callers with the
///     scraper API key get past auth.
///   </item>
///   <item>
///     <c>ASPNETCORE_ENVIRONMENT == "Testing"</c> — hard-coded check,
///     not configurable. Production / Development / Staging never
///     respond.
///   </item>
///   <item>
///     <c>TestFixtures:Enabled == true</c> — config flag in
///     appsettings. Defaults to false. <c>Production</c> + <c>true</c>
///     is fatal at startup (see
///     <c>E2ETestFixturesExtensions.AddE2ETestFixtures</c>).
///   </item>
/// </list>
/// <para>
/// All three must pass for any endpoint to act. Status returns
/// <c>Enabled=false</c> when any gate is down (no information leak
/// about which gate).
/// </para>
/// </summary>
[ApiController]
[Route("api/admin/test-fixtures")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public sealed partial class TestFixturesController : ControllerBase
{
    private readonly IServiceProvider _services;
    private readonly TestFixturesOptions _options;
    private readonly IHostEnvironment _env;
    private readonly ILogger<TestFixturesController> _logger;

    public TestFixturesController(
        IServiceProvider services,
        IOptions<TestFixturesOptions> options,
        IHostEnvironment env,
        ILogger<TestFixturesController> logger)
    {
        _services = services;
        _options = options.Value;
        _env = env;
        _logger = logger;
    }

    /// <summary>
    /// Probe whether the test-fixtures surface is live. Always 200,
    /// never throws — the test fixture polls this on first contact to
    /// confirm the backend is reachable + Testing-mode.
    /// </summary>
    [HttpGet("status")]
    public IActionResult Status()
    {
        var enabled = IsEnabled();
        return Ok(new TestFixturesStatusResponse(
            Enabled: enabled,
            Environment: _env.EnvironmentName,
            Scenarios: enabled ? Enum.GetNames<E2ESeedScenario>() : Array.Empty<string>()));
    }

    /// <summary>
    /// Drop + recreate both EF schemas, then run the named scenario's
    /// seeders. Returns the populated snapshot. Body is empty on the
    /// request side — the scenario goes in the query string so curl
    /// doesn't need a Content-Type.
    /// </summary>
    [HttpPost("reset")]
    [ProducesResponseType<E2ESeedSnapshot>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Reset(
        [FromQuery] E2ESeedScenario scenario = E2ESeedScenario.Default,
        CancellationToken ct = default)
    {
        if (!IsEnabled()) return GateFailure();

        var seeder = _services.GetService<IE2ETestDataSeeder>()
            ?? throw new InvalidOperationException(
                "IE2ETestDataSeeder not registered. Gate logic claimed enabled " +
                "but DI didn't wire the seeder — check E2ETestFixturesExtensions.");

        _logger.LogInformation(
            "E2E reset requested: scenario={Scenario} from {RemoteIp}",
            scenario, HttpContext.Connection.RemoteIpAddress);

        var snapshot = await seeder.ResetAndReseedAsync(scenario, ct);
        // The reset replaces every user row outside the change tracker, so
        // the per-user usage cache cannot invalidate itself here.
        _services.GetRequiredService<ISubscriptionUsageTracker>().Clear();
        // Same for the read-through cache: dashboard/listing entries cached
        // by the previous scenario (5-minute TTLs) would otherwise be served
        // against the freshly reseeded rows.
        await using (var cacheScope = _services.CreateAsyncScope())
        {
            await cacheScope.ServiceProvider.GetRequiredService<ICacheService>().ClearApplicationKeysAsync();
        }
        return Ok(snapshot);
    }

    /// <summary>
    /// Read-only access to the most-recently-seeded snapshot without
    /// forcing a reset. Returns <see cref="E2ESeedSnapshot.Empty"/> if
    /// nothing has been seeded yet.
    /// </summary>
    [HttpGet("snapshot")]
    [ProducesResponseType<E2ESeedSnapshot>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Snapshot(CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();

        var seeder = _services.GetService<IE2ETestDataSeeder>();
        if (seeder is null) return GateFailure();

        return Ok(await seeder.GetCurrentSnapshotAsync(ct));
    }

    // ────────────────────────────────────────────────────────────────────
    // Fine-grained mutation endpoints — used by the E2E test suite's
    // TestFixturesClient to seed per-scenario data the bulk reset doesn't
    // know about (saved searches, price alerts, recent views, atlas seed,
    // boat price changes, sold-flag flips, journey events).
    //
    // Every endpoint:
    //   • passes the same triple-gate as Reset/Snapshot,
    //   • opens a fresh DI scope so callers don't share DbContext state,
    //   • returns the created/updated row in a wire-friendly shape (no
    //     navigation properties, no EF tracking).
    // ────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Resolves the application <c>User.Id</c> (int) given the AspNet
    /// identity user id (string). Used by tests that need to seed rows
    /// keyed on the internal user id without holding a DbContext.
    /// </summary>
    [HttpGet("users/internal-id")]
    public async Task<IActionResult> GetInternalUserId(
        [FromQuery] string aspNetUserId,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var user = await ctx.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, ct);
        if (user is null) return NotFound(new { aspNetUserId });
        return Ok(new { userId = user.Id, aspNetUserId = user.AspNetUserId });
    }

    public sealed record LinkExternalLoginBody(string AspNetUserId, string Provider, string ProviderKey);

    /// <summary>
    /// Attach an external login (Google, Apple) to an identity user so
    /// account-unlink flows can be exercised without a real OAuth round
    /// trip. Idempotent: an existing login for the same provider is replaced.
    /// </summary>
    [HttpPut("external-logins")]
    public async Task<IActionResult> LinkExternalLogin(
        [FromBody] LinkExternalLoginBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(body.AspNetUserId);
        if (user is null) return NotFound(new { body.AspNetUserId });

        foreach (var existing in await userManager.GetLoginsAsync(user))
        {
            if (string.Equals(existing.LoginProvider, body.Provider, StringComparison.OrdinalIgnoreCase))
            {
                await userManager.RemoveLoginAsync(user, existing.LoginProvider, existing.ProviderKey);
            }
        }

        var result = await userManager.AddLoginAsync(user,
            new UserLoginInfo(body.Provider, body.ProviderKey, body.Provider));
        if (!result.Succeeded)
        {
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) });
        }
        return Ok(new { body.AspNetUserId, body.Provider });
    }

    /// <summary>Remove an external login previously attached to a user; no-op when absent.</summary>
    [HttpDelete("external-logins/{provider}")]
    public async Task<IActionResult> UnlinkExternalLogin(
        string provider,
        [FromQuery] string aspNetUserId,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(aspNetUserId);
        if (user is null) return NotFound(new { aspNetUserId });

        var removed = 0;
        foreach (var existing in await userManager.GetLoginsAsync(user))
        {
            if (string.Equals(existing.LoginProvider, provider, StringComparison.OrdinalIgnoreCase))
            {
                var result = await userManager.RemoveLoginAsync(user, existing.LoginProvider, existing.ProviderKey);
                if (result.Succeeded) removed++;
            }
        }
        return Ok(new { aspNetUserId, provider, removed });
    }

    public sealed record CreateSavedSearchBody(
        int UserId,
        string Name,
        string? Make,
        decimal? MinPrice,
        decimal? MaxPrice,
        bool NotificationsEnabled,
        string? FiltersJson,
        bool ClearExisting);

    [HttpPost("saved-searches")]
    public async Task<IActionResult> CreateSavedSearch(
        [FromBody] CreateSavedSearchBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (body.ClearExisting)
        {
            var existing = await ctx.SavedSearches.Where(s => s.UserId == body.UserId).ToListAsync(ct);
            ctx.SavedSearches.RemoveRange(existing);
            await ctx.SaveChangesAsync(ct);
        }

        // Serialize a JSON SearchCriteria from the column-level fields when
        // FiltersJson isn't supplied. The frontend's runSavedSearch reads
        // SearchCriteria (not the column fields) to build the URL query string,
        // so without this the saved search runs with an empty filter set.
        var searchCriteriaJson = body.FiltersJson;
        if (string.IsNullOrEmpty(searchCriteriaJson) &&
            (body.Make != null || body.MinPrice.HasValue || body.MaxPrice.HasValue))
        {
            var crit = new SailNexus.DTOs.Boats.BoatListingSearchRequest
            {
                Makes = body.Make != null ? new List<string> { body.Make } : null,
                MinPrice = body.MinPrice,
                MaxPrice = body.MaxPrice,
            };
            searchCriteriaJson = System.Text.Json.JsonSerializer.Serialize(crit, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            });
        }

        var row = new SavedSearch
        {
            UserId = body.UserId,
            Name = body.Name,
            Make = body.Make,
            MinPrice = body.MinPrice,
            MaxPrice = body.MaxPrice,
            NotificationEnabled = body.NotificationsEnabled,
            EnableAlerts = body.NotificationsEnabled,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            LastRunDate = DateTime.UtcNow.AddHours(-2),
            LastResultCount = 5,
            ResultCount = 5,
            AlertFrequency = 24,
            SearchType = "listings",
            SearchCriteria = searchCriteriaJson,
        };
        ctx.SavedSearches.Add(row);
        await ctx.SaveChangesAsync(ct);

        // When notifications are enabled, the production GET endpoint determines
        // AlertEnabled by joining against AlertSubscriptions (matched on a JSON
        // criteria with the SavedSearchId). Without an active subscription row,
        // the DTO comes back with AlertEnabled=false even though
        // SavedSearch.NotificationEnabled=true. Create the linked subscription
        // here so the dashboard's notification filter and toggle work the same
        // way they do in production.
        if (body.NotificationsEnabled)
        {
            var criteriaJson = SailNexus.Services.Alerts.CriteriaSerializer.Serialize(
                new SavedSearchWatchCriteria
                {
                    SavedSearchId = row.Id,
                    TriggerOnNewListing = true,
                    TriggerOnUpdatedListing = true,
                    TriggerOnPriceChange = false,
                });
            ctx.AlertSubscriptions.Add(new AlertSubscription
            {
                UserId = body.UserId,
                Kind = AlertSubscriptionKind.SavedSearchWatch,
                Name = $"New results: {row.Name}",
                CriteriaJson = criteriaJson,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
            await ctx.SaveChangesAsync(ct);
        }

        return Ok(new { id = row.Id, userId = row.UserId, name = row.Name });
    }

    [HttpDelete("users/{userId:int}/saved-searches")]
    public async Task<IActionResult> ClearSavedSearches(int userId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var existing = await ctx.SavedSearches.Where(s => s.UserId == userId).ToListAsync(ct);
        ctx.SavedSearches.RemoveRange(existing);
        await ctx.SaveChangesAsync(ct);
        return Ok(new { count = existing.Count });
    }

    [HttpPost("saved-searches/{id:int}/new-match-count")]
    public async Task<IActionResult> UpdateSavedSearchNewMatchCount(
        int id,
        [FromBody] UpdateNewMatchCountBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var row = await ctx.SavedSearches.FindAsync(new object?[] { id }, ct);
        if (row is null) return NotFound(new { id });
        row.NewMatchCount = body.NewMatchCount;
        await ctx.SaveChangesAsync(ct);
        return Ok(new { id, newMatchCount = body.NewMatchCount });
    }

    public sealed record UpdateNewMatchCountBody(int NewMatchCount);

    public sealed record CreatePriceAlertBody(
        int UserId,
        int? BoatListingId,
        string? Make,
        string? Model,
        decimal? MinPrice,
        decimal? MaxPrice,
        decimal? MinLength,
        decimal? MaxLength,
        int? MinYear,
        int? MaxYear,
        decimal? TargetPrice,
        int? PercentageDrop,
        string Name,
        bool IsActive,
        bool ClearExisting);

    [HttpPost("price-alerts")]
    public async Task<IActionResult> CreatePriceAlert(
        [FromBody] CreatePriceAlertBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (body.ClearExisting)
        {
            var existing = await ctx.AlertSubscriptions.Where(a => a.UserId == body.UserId).ToListAsync(ct);
            ctx.AlertSubscriptions.RemoveRange(existing);
            await ctx.SaveChangesAsync(ct);
        }

        AlertSubscription alert;
        if (body.BoatListingId is int boatId)
        {
            var crit = new BoatWatchCriteria
            {
                BoatListingId = boatId,
                BasisPrice = body.TargetPrice ?? 0m,
                PriceDropPct = body.PercentageDrop > 0 ? body.PercentageDrop : null,
                WatchAnyPriceChange = (body.PercentageDrop ?? 0) == 0,
                WatchListingRemoved = true,
                WatchListingReturned = true,
            };
            alert = new AlertSubscription
            {
                UserId = body.UserId,
                Kind = AlertSubscriptionKind.BoatWatch,
                Name = body.Name,
                CriteriaJson = CriteriaSerializer.Serialize(crit),
                IsActive = body.IsActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
        }
        else
        {
            var crit = new SavedSearchWatchCriteria
            {
                Makes = body.Make is null ? null : new List<string> { body.Make },
                Models = body.Model is null ? null : new List<string> { body.Model },
                MinPrice = body.MinPrice,
                MaxPrice = body.MaxPrice,
                MinLength = body.MinLength,
                MaxLength = body.MaxLength,
                MinYear = body.MinYear,
                MaxYear = body.MaxYear,
                TriggerOnNewListing = true,
                TriggerOnUpdatedListing = true,
            };
            alert = new AlertSubscription
            {
                UserId = body.UserId,
                Kind = AlertSubscriptionKind.SavedSearchWatch,
                Name = body.Name,
                CriteriaJson = CriteriaSerializer.Serialize(crit),
                IsActive = body.IsActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
        }

        ctx.AlertSubscriptions.Add(alert);
        await ctx.SaveChangesAsync(ct);
        return Ok(new { id = alert.Id, userId = alert.UserId, kind = alert.Kind.ToString() });
    }

    public sealed record SetupFavoritesBody(int UserId, int Count, bool ClearExisting);

    [HttpPost("favorites/setup")]
    public async Task<IActionResult> SetupFavorites(
        [FromBody] SetupFavoritesBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (body.ClearExisting)
        {
            var existing = await ctx.UserFavorites.Where(f => f.UserId == body.UserId).ToListAsync(ct);
            ctx.UserFavorites.RemoveRange(existing);
            await ctx.SaveChangesAsync(ct);
        }

        // Favorite the newest listings first. The catalog lists oldest ids
        // first, so filling from the top would leave a limit-test user with
        // every card on page one already saved and nothing left to click.
        var boats = await ctx.BoatListings
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.Id)
            .Take(body.Count)
            .ToListAsync(ct);
        for (var i = boats.Count; i < body.Count; i++)
        {
            var boat = new BoatListing
            {
                Title = $"E2E Favorite Test Boat {i + 1}",
                Make = i % 2 == 0 ? "Catalina" : "Beneteau",
                Model = $"TestModel {30 + i}",
                Year = 2020,
                Price = 75000 + (i * 10000),
                LengthOverall = 35 + i,
                IsActive = true,
                Source = "E2E Test",
                SourceUrl = $"https://e2e-test.example.com/boats/fav-{Guid.NewGuid():N}",
            };
            ctx.BoatListings.Add(boat);
            await ctx.SaveChangesAsync(ct);
            boats.Add(boat);
        }

        var firstId = 0;
        foreach (var boat in boats.Take(body.Count))
        {
            if (firstId == 0) firstId = boat.Id;
            var exists = await ctx.UserFavorites.AnyAsync(
                f => f.UserId == body.UserId && f.BoatListingId == boat.Id, ct);
            if (!exists)
            {
                ctx.UserFavorites.Add(new UserFavorite
                {
                    UserId = body.UserId,
                    BoatListingId = boat.Id,
                    CreatedDate = DateTime.UtcNow,
                    Notes = "E2E test favorite",
                });
            }
        }

        await ctx.SaveChangesAsync(ct);
        await InvalidateUserDashboardCacheAsync(scope, ctx, body.UserId, ct);
        return Ok(new { firstBoatId = firstId, count = body.Count });
    }

    public sealed record SetupRecentViewsBody(int UserId, int Count, bool ClearExisting);

    [HttpPost("recent-views/setup")]
    public async Task<IActionResult> SetupRecentViews(
        [FromBody] SetupRecentViewsBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (body.ClearExisting)
        {
            var existing = await ctx.UserBoatViews.Where(v => v.UserId == body.UserId).ToListAsync(ct);
            ctx.UserBoatViews.RemoveRange(existing);
            await ctx.SaveChangesAsync(ct);
        }

        var boats = await ctx.BoatListings.Where(b => b.IsActive).Take(body.Count).ToListAsync(ct);
        for (var i = boats.Count; i < body.Count; i++)
        {
            var boat = new BoatListing
            {
                Title = $"E2E Recent View Test Boat {i + 1}",
                Make = i % 2 == 0 ? "Catalina" : "Beneteau",
                Model = $"RecentModel {30 + i}",
                Year = 2020,
                Price = 80000 + (i * 15000),
                LengthOverall = 35 + i,
                IsActive = true,
                Source = "E2E Test",
                SourceUrl = $"https://e2e-test.example.com/boats/recent-{Guid.NewGuid():N}",
            };
            ctx.BoatListings.Add(boat);
            await ctx.SaveChangesAsync(ct);
            boats.Add(boat);
        }

        var index = 0;
        foreach (var boat in boats.Take(body.Count))
        {
            ctx.UserBoatViews.Add(new UserBoatView
            {
                UserId = body.UserId,
                BoatListingId = boat.Id,
                ViewedAt = DateTime.UtcNow.AddHours(-(index * 2)),
            });
            index++;
        }

        await ctx.SaveChangesAsync(ct);
        await InvalidateUserDashboardCacheAsync(scope, ctx, body.UserId, ct);
        return Ok(new { count = body.Count });
    }

    /// <summary>
    /// Fixture writes bypass the managers, so the manager-side dashboard
    /// cache invalidation never runs. Without this, a dashboard the
    /// scenario already opened keeps serving its cached (empty) widgets
    /// for 5 minutes and the seeded rows never appear after a refresh.
    /// Key shape matches DashboardManager.InvalidateDashboardCacheAsync.
    /// </summary>
    private static async Task InvalidateUserDashboardCacheAsync(
        AsyncServiceScope scope, SailboatNexusContext ctx, int userId, CancellationToken ct)
    {
        var aspNetUserId = await ctx.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.AspNetUserId)
            .FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(aspNetUserId)) return;
        await scope.ServiceProvider.GetRequiredService<ICacheService>()
            .RemoveByPatternAsync($"dashboard:*{aspNetUserId}*", ct);
    }

    public sealed record JourneyEventSeed(string EventType, int BoatId, string TimestampOffset);

    public sealed record SeedJourneyEventsBody(
        string AspNetUserId,
        string Email,
        IReadOnlyList<JourneyEventSeed> Events);

    /// <summary>
    /// Bulk-seed journey-relevant rows (User, BoatListing, UserFavorite)
    /// so the JourneyManager collectors project events for the test user.
    /// Idempotent — pre-existing rows are reused.
    /// </summary>
    [HttpPost("journey-events")]
    public async Task<IActionResult> SeedJourneyEvents(
        [FromBody] SeedJourneyEventsBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var user = await ctx.Users.FirstOrDefaultAsync(u => u.AspNetUserId == body.AspNetUserId, ct);
        if (user is null)
        {
            user = new User
            {
                AspNetUserId = body.AspNetUserId,
                Email = body.Email,
                FirstName = "E2E",
                LastName = "User",
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
            };
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync(ct);
        }

        // The gherkin's BoatId is a 1-based ordinal into the scenario-seeded
        // BoatListings, NOT a database PK (which is Identity-generated and
        // can't be explicitly inserted). Map ordinal → real DB id once.
        var seededBoats = await ctx.BoatListings
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .ToListAsync(ct);
        if (seededBoats.Count == 0)
        {
            return BadRequest(new
            {
                error = "No BoatListings seeded — call /reset?scenario=Journey first.",
            });
        }

        int ResolveBoatId(int ordinal)
        {
            if (ordinal < 1 || ordinal > seededBoats.Count)
            {
                throw new InvalidOperationException(
                    $"Journey boat ordinal {ordinal} out of range (have {seededBoats.Count} seeded boats).");
            }
            return seededBoats[ordinal - 1];
        }

        foreach (var ev in body.Events)
        {
            var resolvedBoatId = ResolveBoatId(ev.BoatId);
            var ts = ResolveJourneyOffset(ev.TimestampOffset);
            var existing = await ctx.UserFavorites.FirstOrDefaultAsync(
                f => f.UserId == user.Id && f.BoatListingId == resolvedBoatId, ct);
            if (existing is null)
            {
                ctx.UserFavorites.Add(new UserFavorite
                {
                    UserId = user.Id,
                    BoatListingId = resolvedBoatId,
                    CreatedDate = ts,
                    StatusChangedAt = ts,
                });
            }
            else
            {
                existing.CreatedDate = ts;
                existing.StatusChangedAt = ts;
            }
        }
        await ctx.SaveChangesAsync(ct);
        return Ok(new { userId = user.Id, count = body.Events.Count });
    }

    private static DateTime ResolveJourneyOffset(string offset)
    {
        var now = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(offset)) return now;
        var trimmed = offset.Trim().ToLowerInvariant();
        var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !int.TryParse(parts[0], out var n)) return now;
        return parts[1] switch
        {
            "day" or "days" => now.AddDays(-n),
            "hour" or "hours" => now.AddHours(-n),
            "minute" or "minutes" => now.AddMinutes(-n),
            "week" or "weeks" => now.AddDays(-n * 7),
            "month" or "months" => now.AddMonths(-n),
            _ => now,
        };
    }

    /// <summary>
    /// Idempotent atlas seed. <c>TruncateAllDataAsync</c> wipes the
    /// migration-seeded taxonomy (pillars + topics, EF <c>HasData</c>) and
    /// the boot-time content corpus (codex entries, glossary, quizzes, labs,
    /// ports, voyages). This re-applies both: the taxonomy straight from the
    /// EF model's seed data with identity insert so ids match production,
    /// then the same <see cref="AtlasContentSeedRunner"/> upsert that runs
    /// at startup.
    /// </summary>
    [HttpPost("atlas-seed")]
    public async Task<IActionResult> SeedAtlas(CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var pillarsAdded = await EfModelSeedApplier.ApplyMissingAsync<Pillar>(ctx, ct);
        var topicsAdded = await EfModelSeedApplier.ApplyMissingAsync<Topic>(ctx, ct);

        var runner = scope.ServiceProvider.GetRequiredService<AtlasContentSeedRunner>();
        var contentSeeded = await runner.SeedContentAsync(scope.ServiceProvider, ct);

        var entries = await ctx.AtlasCodexEntries.CountAsync(ct);
        var glossary = await ctx.AtlasGlossaryTerms.CountAsync(ct);
        var labs = await ctx.AtlasInteractiveLabs.CountAsync(ct);
        return Ok(new { pillarsAdded, topicsAdded, contentSeeded, entries, glossary, labs });
    }

    public sealed record UpdateBoatPriceBody(decimal NewPrice, string? Currency);

    [HttpPost("boats/{id:int}/price")]
    public async Task<IActionResult> UpdateBoatPrice(
        int id,
        [FromBody] UpdateBoatPriceBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var boat = await ctx.BoatListings.FindAsync(new object?[] { id }, ct);
        if (boat is null) return NotFound(new { id });
        boat.Price = body.NewPrice;
        await ctx.SaveChangesAsync(ct);
        return Ok(new { id, price = boat.Price });
    }

    [HttpPost("boats/{id:int}/sold")]
    public async Task<IActionResult> MarkBoatSold(int id, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var boat = await ctx.BoatListings.FindAsync(new object?[] { id }, ct);
        if (boat is null) return NotFound(new { id });
        boat.SoldDate = DateTime.UtcNow;
        boat.IsActive = false;
        await ctx.SaveChangesAsync(ct);
        return Ok(new { id, soldDate = boat.SoldDate });
    }

    public sealed record CreateBoatBody(
        string Title,
        string Make,
        string Model,
        int Year,
        decimal Price,
        decimal LengthOverall,
        string? Location,
        string? HullMaterial,
        string? RigType);

    [HttpPost("boats")]
    public async Task<IActionResult> CreateBoat(
        [FromBody] CreateBoatBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var boat = new BoatListing
        {
            Title = body.Title,
            Make = body.Make,
            Model = body.Model,
            Year = body.Year,
            Price = body.Price,
            LengthOverall = body.LengthOverall,
            City = body.Location?.Split(',').FirstOrDefault()?.Trim(),
            State = body.Location?.Split(',').LastOrDefault()?.Trim(),
            HullMaterial = body.HullMaterial,
            RigType = body.RigType,
            IsActive = true,
            Source = "E2E Test",
            SourceUrl = $"https://e2e-test.example.com/boats/{Guid.NewGuid():N}",
        };
        ctx.BoatListings.Add(boat);
        await ctx.SaveChangesAsync(ct);
        return Ok(new { id = boat.Id, title = boat.Title, make = boat.Make });
    }

    public sealed record BoatSearchBody(
        string? Make,
        decimal? MinPrice,
        decimal? MaxPrice,
        int? MinYear,
        int? MaxYear,
        int Page,
        int PageSize);

    [HttpPost("boats/search")]
    public async Task<IActionResult> SearchBoats(
        [FromBody] BoatSearchBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var page = body.Page <= 0 ? 1 : body.Page;
        var pageSize = body.PageSize <= 0 ? 20 : body.PageSize;
        var query = ctx.BoatListings.AsNoTracking().Where(b => b.IsActive);
        if (!string.IsNullOrEmpty(body.Make)) query = query.Where(b => b.Make == body.Make);
        if (body.MinPrice.HasValue) query = query.Where(b => b.Price >= body.MinPrice.Value);
        if (body.MaxPrice.HasValue) query = query.Where(b => b.Price <= body.MaxPrice.Value);
        if (body.MinYear.HasValue) query = query.Where(b => b.Year >= body.MinYear.Value);
        if (body.MaxYear.HasValue) query = query.Where(b => b.Year <= body.MaxYear.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(b => b.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new
            {
                id = b.Id,
                title = b.Title,
                make = b.Make,
                model = b.Model,
                year = b.Year,
                price = b.Price,
                lengthOverall = b.LengthOverall,
            })
            .ToListAsync(ct);

        return Ok(new
        {
            items = rows,
            totalCount = total,
            page,
            pageSize,
            totalPages = (int)Math.Ceiling((double)total / pageSize),
        });
    }

    public sealed record SeedScenarioBody(string Scenario);

    /// <summary>
    /// Seed an additional, scenario-specific data set on top of whatever
    /// the main reset already populated. Mirrors the in-process
    /// <c>E2ETestServerFixture.SeedScenarioAsync(TestDataScenario)</c>
    /// switch — used by external-stack mode where the test process has
    /// no DbContext handle.
    /// </summary>
    [HttpPost("seed-scenario")]
    public async Task<IActionResult> SeedScenario(
        [FromBody] SeedScenarioBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var scenario = (body.Scenario ?? string.Empty).Trim();
        var added = scenario switch
        {
            "SearchTesting" => await SeedSearchTestingAsync(ctx, ct),
            "ComparisonTesting" => await SeedComparisonTestingAsync(ctx, ct),
            "AlertTesting" => await SeedAlertTestingAsync(ctx, ct),
            "BasicSet" => await SeedBasicSetAsync(ctx, ct),
            "PremiumFeatures" => await SeedPremiumFeaturesAsync(ctx, ct),
            _ => -1,
        };
        if (added < 0) return BadRequest(new { error = $"Unknown scenario '{scenario}'" });
        return Ok(new { scenario, added });
    }

    private static async Task<int> SeedSearchTestingAsync(SailboatNexusContext ctx, CancellationToken ct)
    {
        var makes = new[] { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria", "Lagoon", "Fountaine Pajot", "Dufour", "Hanse", "Nautor Swan" };
        var locations = new[] { "San Diego, CA", "Annapolis, MD", "Newport, RI", "Miami, FL", "Seattle, WA", "Charleston, SC", "Fort Lauderdale, FL", "San Francisco, CA" };
        var conditions = new[] { "Excellent", "Good", "Fair" };
        var random = new Random(42);
        for (int i = 0; i < 50; i++)
        {
            var make = makes[random.Next(makes.Length)];
            var locParts = locations[random.Next(locations.Length)].Split(',');
            ctx.BoatListings.Add(new BoatListing
            {
                Title = $"{make} Model {25 + random.Next(30)} (search-testing #{i})",
                Make = make,
                Model = $"Model {25 + random.Next(30)}",
                Year = 2005 + random.Next(19),
                Price = 25000 + random.Next(500000),
                LengthOverall = 25 + random.Next(35),
                Beam = 8 + random.Next(17),
                Draft = 3 + random.Next(8),
                City = locParts[0].Trim(),
                State = locParts.Length > 1 ? locParts[1].Trim() : "USA",
                Condition = conditions[random.Next(conditions.Length)],
                IsActive = true,
                Source = "E2E Test",
                SourceUrl = $"https://e2e-test.example.com/boats/search-{Guid.NewGuid():N}",
            });
        }
        await ctx.SaveChangesAsync(ct);
        return 50;
    }

    private static async Task<int> SeedBasicSetAsync(SailboatNexusContext ctx, CancellationToken ct)
    {
        var makes = new[] { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria" };
        var random = new Random(42);
        for (int i = 0; i < 10; i++)
        {
            ctx.BoatListings.Add(new BoatListing
            {
                Title = $"{makes[i % makes.Length]} basic-set #{i}",
                Make = makes[i % makes.Length],
                Model = $"Model {30 + i}",
                Year = 2010 + random.Next(14),
                Price = 50000 + random.Next(200000),
                LengthOverall = 30 + i,
                City = "San Diego",
                State = "CA",
                IsActive = true,
                Source = "E2E Test",
                SourceUrl = $"https://e2e-test.example.com/boats/basic-{Guid.NewGuid():N}",
            });
        }
        await ctx.SaveChangesAsync(ct);
        return 10;
    }

    private static async Task<int> SeedComparisonTestingAsync(SailboatNexusContext ctx, CancellationToken ct)
    {
        var baseSpecs = new (string Make, string Model, int Year, decimal Price, decimal Length)[]
        {
            ("Beneteau", "Oceanis 40", 2020, 275000m, 40.0m),
            ("Jeanneau", "Sun Odyssey 41", 2019, 285000m, 41.0m),
            ("Bavaria", "Cruiser 41", 2020, 260000m, 41.0m),
            ("Dufour", "410", 2021, 295000m, 40.5m),
            ("Hanse", "418", 2020, 290000m, 41.8m),
        };
        foreach (var (make, model, year, price, length) in baseSpecs)
        {
            ctx.BoatListings.Add(new BoatListing
            {
                Title = $"{make} {model} ({year})",
                Make = make,
                Model = model,
                Year = year,
                Price = price,
                LengthOverall = length,
                City = "Annapolis",
                State = "MD",
                IsActive = true,
                Source = "E2E Test",
                SourceUrl = $"https://e2e-test.example.com/boats/cmp-{Guid.NewGuid():N}",
            });
        }
        await ctx.SaveChangesAsync(ct);
        return baseSpecs.Length;
    }

    private static async Task<int> SeedAlertTestingAsync(SailboatNexusContext ctx, CancellationToken ct)
    {
        var droppingPriceBoat = new BoatListing
        {
            Title = "Beneteau Oceanis 45 (alert-testing)",
            Make = "Beneteau",
            Model = "Oceanis 45",
            Year = 2018,
            Price = 275000,
            LengthOverall = 45,
            City = "Miami",
            State = "FL",
            IsActive = true,
            Source = "E2E Test",
            SourceUrl = $"https://e2e-test.example.com/boats/alert-{Guid.NewGuid():N}",
        };
        ctx.BoatListings.Add(droppingPriceBoat);
        await ctx.SaveChangesAsync(ct);
        return 1;
    }

    private static async Task<int> SeedPremiumFeaturesAsync(SailboatNexusContext ctx, CancellationToken ct)
    {
        var proUser = new User
        {
            Email = "premium-test@test.com",
            FirstName = "Premium",
            LastName = "Tester",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
        };
        ctx.Users.Add(proUser);
        await ctx.SaveChangesAsync(ct);
        return 1;
    }

    private bool IsEnabled()
        => _options.Enabled
           && (_env.IsEnvironment("Testing") || _env.IsEnvironment("E2E"))
           && !_env.IsProduction();

    private IActionResult GateFailure()
        => StatusCode(StatusCodes.Status403Forbidden, new TestFixturesStatusResponse(
            Enabled: false,
            Environment: _env.EnvironmentName,
            Scenarios: Array.Empty<string>()));
}

public sealed record TestFixturesStatusResponse(
    bool Enabled,
    string Environment,
    IReadOnlyList<string> Scenarios);
