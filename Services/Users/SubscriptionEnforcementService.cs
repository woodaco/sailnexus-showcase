using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;

namespace SailNexus.Services.Users;
public class SubscriptionEnforcementService : ISubscriptionEnforcementService
{
    private readonly SailboatNexusContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<SubscriptionEnforcementService> _logger;
    private readonly ICacheService _cache;
    private readonly TimeProvider _clock;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan AdminCacheDuration = TimeSpan.FromMinutes(5);

    // Admin roles that bypass all subscription limits
    private static readonly string[] AdminRoles = { "Admin", "SuperAdmin" };

    // W3-3: plan-features lookup deferred to SubscriptionPlanCatalog so the
    // catalog is the single source. The earlier hardcoded dictionary here
    // drifted out of sync with the catalog (free alerts: 3 vs 1, saved
    // searches: 1 vs 0) — every read now projects through
    // SubscriptionPlanCatalog.GetPlanFeatures(planId).

    // Upgrade path mapping
    private static readonly Dictionary<string, (string planId, string planName)> UpgradePath = new()
    {
        [nameof(SubscriptionPlanId.Free).ToLowerInvariant()] = (nameof(SubscriptionPlanId.Basic).ToLowerInvariant(), "Basic"),
        [nameof(SubscriptionPlanId.Basic).ToLowerInvariant()] = (nameof(SubscriptionPlanId.Pro).ToLowerInvariant(), "Pro"),
        [nameof(SubscriptionPlanId.Pro).ToLowerInvariant()] = (nameof(SubscriptionPlanId.Enterprise).ToLowerInvariant(), "Enterprise"),
        [nameof(SubscriptionPlanId.Enterprise).ToLowerInvariant()] = (nameof(SubscriptionPlanId.Enterprise).ToLowerInvariant(), "Enterprise"),
        [Testing.E2EFixturePlans.FavoritesLimit50] = (nameof(SubscriptionPlanId.Pro).ToLowerInvariant(), "Pro")
    };

    // Feature-specific upgrade suggestions
    private static readonly Dictionary<string, (string planId, string planName)> FeatureUpgrades = new()
    {
        ["ai_features"] = (nameof(SubscriptionPlanId.Pro).ToLowerInvariant(), "Pro"),
        ["sms"] = (nameof(SubscriptionPlanId.Pro).ToLowerInvariant(), "Pro"),
        ["export_csv"] = (nameof(SubscriptionPlanId.Basic).ToLowerInvariant(), "Basic"),
        ["export_full"] = (nameof(SubscriptionPlanId.Pro).ToLowerInvariant(), "Pro"),
        ["scrapers"] = (nameof(SubscriptionPlanId.Enterprise).ToLowerInvariant(), "Enterprise"),
        ["api_access"] = (nameof(SubscriptionPlanId.Enterprise).ToLowerInvariant(), "Enterprise")
    };

    public SubscriptionEnforcementService(
        SailboatNexusContext context,
        UserManager<ApplicationUser> userManager,
        ILogger<SubscriptionEnforcementService> logger,
        ICacheService cache,
        TimeProvider? clock = null)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
        _cache = cache;
        // S08 (FIND-101): entitlement is time-dependent (period end, past-due grace); the
        // clock is injectable so the grace boundary is testable to the second.
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<bool> IsAdminAsync(int userId)
    {
        var cacheKey = $"is_admin_{userId}";

        var cachedIsAdmin = await _cache.GetAsync<bool?>(cacheKey);
        if (cachedIsAdmin.HasValue)
        {
            return cachedIsAdmin.Value;
        }

        try
        {
            var aspNetUserId = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.AspNetUserId)
                .FirstOrDefaultAsync();

            if (string.IsNullOrEmpty(aspNetUserId))
            {
                return false;
            }

            var user = await _userManager.FindByIdAsync(aspNetUserId);
            if (user == null)
            {
                return false;
            }

            var roles = await _userManager.GetRolesAsync(user);
            var isAdmin = roles.Any(r => AdminRoles.Contains(r, StringComparer.OrdinalIgnoreCase));

            await _cache.SetAsync(cacheKey, (bool?)isAdmin, AdminCacheDuration);
            return isAdmin;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking admin status for user {UserId}", userId);
            return false;
        }
    }

    public async Task<EnforcementResult> CanCreateAlertAsync(int userId)
    {
        // ADMIN BYPASS: Admins can create unlimited alerts
        if (await IsAdminAsync(userId))
        {
            _logger.LogDebug("Admin user {UserId} bypassing alert limit check", userId);
            return EnforcementResult.Allow("alerts", 0, -1);
        }

        var limits = await GetLimitsAsync(userId);

        if (limits.MaxAlerts == -1)
        {
            return EnforcementResult.Allow("alerts", limits.CurrentAlerts, -1);
        }

        if (limits.CurrentAlerts >= limits.MaxAlerts)
        {
            var upgrade = GetUpgradeSuggestion(limits.PlanId);
            return EnforcementResult.Deny("alerts", limits.CurrentAlerts, limits.MaxAlerts, upgrade.planId, upgrade.planName);
        }

        return EnforcementResult.Allow("alerts", limits.CurrentAlerts, limits.MaxAlerts);
    }

    public async Task<EnforcementResult> CanAddFavoriteAsync(int userId)
    {
        // ADMIN BYPASS: Admins can add unlimited favorites
        if (await IsAdminAsync(userId))
        {
            _logger.LogDebug("Admin user {UserId} bypassing favorites limit check", userId);
            return EnforcementResult.Allow("favorites", 0, -1);
        }

        var limits = await GetLimitsAsync(userId);

        if (limits.MaxFavorites == -1)
        {
            return EnforcementResult.Allow("favorites", limits.CurrentFavorites, -1);
        }

        if (limits.CurrentFavorites >= limits.MaxFavorites)
        {
            var upgrade = GetUpgradeSuggestion(limits.PlanId);
            return EnforcementResult.Deny("favorites", limits.CurrentFavorites, limits.MaxFavorites, upgrade.planId, upgrade.planName);
        }

        return EnforcementResult.Allow("favorites", limits.CurrentFavorites, limits.MaxFavorites);
    }

    public async Task<EnforcementResult> CanCreateScraperAsync(int userId)
    {
        // ADMIN BYPASS: Admins can create unlimited scrapers
        if (await IsAdminAsync(userId))
        {
            _logger.LogDebug("Admin user {UserId} bypassing scraper limit check", userId);
            return EnforcementResult.Allow("scrapers", 0, -1);
        }

        var features = await GetPlanFeaturesAsync(userId);

        // Only Enterprise users can create scrapers
        if (!features.CanCreateScrapers)
        {
            _logger.LogInformation("User {UserId} on {Plan} plan cannot create scrapers - Enterprise required", userId, features.PlanName);
            return EnforcementResult.DenyFeature("scrapers", "enterprise", "Enterprise");
        }

        return EnforcementResult.Allow("scrapers", 0, -1);
    }

    public async Task<EnforcementResult> CanSaveSearchAsync(int userId)
    {
        // ADMIN BYPASS: Admins can save unlimited searches
        if (await IsAdminAsync(userId))
        {
            _logger.LogDebug("Admin user {UserId} bypassing saved search limit check", userId);
            return EnforcementResult.Allow("saved_searches", 0, -1);
        }

        var limits = await GetLimitsAsync(userId);

        // Free users cannot save searches at all (MaxSavedSearches = 0)
        if (limits.MaxSavedSearches == 0)
        {
            var upgrade = GetUpgradeSuggestion(limits.PlanId);
            _logger.LogInformation("User {UserId} on {Plan} plan cannot save searches - upgrade required", userId, limits.PlanName);
            return EnforcementResult.Deny("saved_searches", limits.CurrentSavedSearches, 0, upgrade.planId, upgrade.planName);
        }

        if (limits.MaxSavedSearches == -1)
        {
            return EnforcementResult.Allow("saved_searches", limits.CurrentSavedSearches, -1);
        }

        if (limits.CurrentSavedSearches >= limits.MaxSavedSearches)
        {
            var upgrade = GetUpgradeSuggestion(limits.PlanId);
            return EnforcementResult.Deny("saved_searches", limits.CurrentSavedSearches, limits.MaxSavedSearches, upgrade.planId, upgrade.planName);
        }

        return EnforcementResult.Allow("saved_searches", limits.CurrentSavedSearches, limits.MaxSavedSearches);
    }

    public async Task<bool> CanUseAIFeaturesAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanUseAI;
    }

    public async Task<bool> CanUseSMSAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanUseSMS;
    }

    public async Task<bool> CanExportCSVAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanExportCSV;
    }

    public async Task<bool> CanExportExcelPdfAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanExportExcelPdf;
    }

    public async Task<bool> CanCreateScrapersAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanCreateScrapers;
    }

    public async Task<bool> CanAccessAPIAsync(int userId)
    {
        if (await IsAdminAsync(userId)) return true;
        var features = await GetPlanFeaturesAsync(userId);
        return features.CanAccessAPI;
    }

    public async Task<PlanFeatures> GetPlanFeaturesAsync(int userId)
    {
        var cacheKey = $"plan_features_{userId}";

        var cachedFeatures = await _cache.GetAsync<PlanFeatures>(cacheKey);
        if (cachedFeatures != null)
        {
            return cachedFeatures;
        }

        try
        {
            if (await IsAdminAsync(userId))
            {
                var adminFeatures = new PlanFeatures
                {
                    MaxFavorites = -1,
                    MaxAlerts = -1,
                    MaxSavedSearches = -1,
                    CanUseAI = true,
                    CanUseSMS = true,
                    CanExportCSV = true,
                    CanExportExcelPdf = true,
                    CanCreateScrapers = true,
                    CanAccessAPI = true,
                    PlanId = "admin",
                    PlanName = "Administrator"
                };
                await _cache.SetAsync(cacheKey, adminFeatures, AdminCacheDuration);
                return adminFeatures;
            }

            var subscription = await _context.UserSubscriptions
                .Where(s => s.UserId == userId)
                .ActiveSubscriptions(_clock.GetUtcNow().UtcDateTime)
                .NewestFirst()
                .FirstOrDefaultAsync();

            var planId = subscription?.PlanId ?? "free";
            var features = SubscriptionPlanCatalog.GetPlanFeatures(planId);

            var result = new PlanFeatures
            {
                MaxFavorites = features.MaxFavorites,
                MaxAlerts = features.MaxAlerts,
                MaxSavedSearches = features.MaxSavedSearches,
                CanUseAI = features.CanUseAI,
                CanUseSMS = features.CanUseSMS,
                CanExportCSV = features.CanExportCSV,
                CanExportExcelPdf = features.CanExportExcelPdf,
                CanCreateScrapers = features.CanCreateScrapers,
                CanAccessAPI = features.CanAccessAPI,
                PlanId = features.PlanId,
                PlanName = features.PlanName
            };

            await _cache.SetAsync(cacheKey, result, CacheDuration);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting plan features for user {UserId}", userId);
            return SubscriptionPlanCatalog.GetPlanFeatures("free");
        }
    }

    public async Task<SubscriptionLimits> GetLimitsAsync(int userId)
    {
        var cacheKey = $"subscription_limits_{userId}";

        var cachedLimits = await _cache.GetAsync<SubscriptionLimits>(cacheKey);
        if (cachedLimits != null)
        {
            return cachedLimits;
        }

        try
        {
            var isAdmin = await IsAdminAsync(userId);

            if (isAdmin)
            {
                var adminLimits = new SubscriptionLimits
                {
                    PlanId = "admin",
                    PlanName = "Administrator",
                    IsAdmin = true,
                    MaxAlerts = -1,
                    MaxFavorites = -1,
                    MaxScrapers = -1,
                    MaxSavedSearches = -1,
                    CanUseAI = true,
                    CanUseSMS = true,
                    CanExportCSV = true,
                    CanExportExcelPdf = true,
                    CanCreateScrapers = true,
                    CanAccessAPI = true
                };
                await _cache.SetAsync(cacheKey, adminLimits, AdminCacheDuration);
                return adminLimits;
            }

            var subscription = await _context.UserSubscriptions
                .Where(s => s.UserId == userId)
                .ActiveSubscriptions(_clock.GetUtcNow().UtcDateTime)
                .NewestFirst()
                .FirstOrDefaultAsync();

            var planId = subscription?.PlanId ?? "free";
            var planFeatures = SubscriptionPlanCatalog.GetPlanFeatures(planId);

            var user = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.AspNetUserId })
                .FirstOrDefaultAsync();

            var aspNetUserId = user?.AspNetUserId ?? "";

            var currentAlerts = await _context.AlertSubscriptions
                .Where(s => s.UserId == userId
                    && s.IsActive
                    && (s.PausedUntil == null || s.PausedUntil <= DateTime.UtcNow))
                .CountAsync();

            var currentFavoritesListings = await _context.UserFavorites
                .Where(f => f.UserId == userId)
                .CountAsync();

            var currentFavoritesBoats = await _context.UserFavoriteBoats
                .Where(f => f.UserId == userId)
                .CountAsync();

            var currentFavorites = currentFavoritesListings + currentFavoritesBoats;

            var currentScrapers = await _context.ScraperConfigurations
                .Where(s => s.CreatedBy == aspNetUserId && s.IsActive)
                .CountAsync();

            var currentSavedSearches = await _context.SavedSearches
                .Where(s => s.UserId == userId && s.IsActive)
                .CountAsync();

            var limits = new SubscriptionLimits
            {
                PlanId = planId,
                PlanName = planFeatures.PlanName,
                IsAdmin = false,
                MaxAlerts = planFeatures.MaxAlerts,
                MaxFavorites = planFeatures.MaxFavorites,
                MaxScrapers = planFeatures.CanCreateScrapers ? -1 : 0,
                MaxSavedSearches = planFeatures.MaxSavedSearches,
                CurrentAlerts = currentAlerts,
                CurrentFavorites = currentFavorites,
                CurrentScrapers = currentScrapers,
                CurrentSavedSearches = currentSavedSearches,
                CanUseAI = planFeatures.CanUseAI,
                CanUseSMS = planFeatures.CanUseSMS,
                CanExportCSV = planFeatures.CanExportCSV,
                CanExportExcelPdf = planFeatures.CanExportExcelPdf,
                CanCreateScrapers = planFeatures.CanCreateScrapers,
                CanAccessAPI = planFeatures.CanAccessAPI
            };

            await _cache.SetAsync(cacheKey, limits, CacheDuration);
            return limits;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting subscription limits for user {UserId}", userId);

            return new SubscriptionLimits();
        }
    }

    private static (string planId, string planName) GetUpgradeSuggestion(string currentPlanId)
    {
        return UpgradePath.GetValueOrDefault(currentPlanId, ("basic", "Basic"));
    }

}
