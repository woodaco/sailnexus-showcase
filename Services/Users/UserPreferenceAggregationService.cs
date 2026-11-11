using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Users;

/// <summary>
/// Implementation of <see cref="IUserPreferenceAggregationService"/> backed by
/// the SailNexus EF context and IMemoryCache. See interface for the
/// architectural rationale (per-user 5-min TTL, explicit + implicit fusion).
/// </summary>
public sealed class UserPreferenceAggregationService : IUserPreferenceAggregationService
{
    private readonly SailboatNexusContext _context;
    private readonly IMemoryCache _cache;
    private readonly ILogger<UserPreferenceAggregationService> _logger;

    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private const int RecentViewWindow = 50;
    private const int TopMakesCount = 5;
    private const int TopLocationsCount = 5;
    private const int TopSearchPatternsCount = 5;
    private const int TopCategoriesCount = 5;

    public UserPreferenceAggregationService(
        SailboatNexusContext context,
        IMemoryCache cache,
        ILogger<UserPreferenceAggregationService> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    public async Task<RecommendationPreferencesDto> GetUserPreferencesAsync(int userId, CancellationToken ct)
    {
        var cacheKey = $"user-prefs:{userId}";
        if (_cache.TryGetValue<RecommendationPreferencesDto>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var entity = await _context.UserPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(up => up.UserId == userId, ct);

        var dto = new RecommendationPreferencesDto();

        if (entity is not null)
        {
            dto.PreferredBoatTypes = entity.PreferredBoatTypes ?? new List<string>();
            dto.BudgetMin = entity.PreferredMinPrice ?? entity.MinPrice;
            dto.BudgetMax = entity.PreferredMaxPrice ?? entity.MaxPrice ?? entity.MaxBudget;
            dto.PreferredLocations = entity.PreferredLocations ?? new List<string>();
            dto.MinLength = entity.PreferredMinLength.HasValue
                ? (decimal?)entity.PreferredMinLength.Value
                : entity.MinLength;
            dto.MaxLength = entity.PreferredMaxLength.HasValue
                ? (decimal?)entity.PreferredMaxLength.Value
                : entity.MaxLength;
            dto.PreferredMakes = entity.PreferredMakes ?? new List<string>();
            dto.RequiredFeatures = entity.RequiredFeatures ?? new List<string>();
            dto.Exclusions = entity.AvoidFeatures ?? new List<string>();
            dto.ExperienceLevel = MapExperienceLevel(entity.ExperienceLevel);
            dto.IntendedUse = string.IsNullOrWhiteSpace(entity.IntendedUse) ? null : entity.IntendedUse;
        }

        // Enhance missing makes from behavior (favorites + recent views, union, top 5 by frequency)
        if (dto.PreferredMakes.Count == 0)
        {
            dto.PreferredMakes = await GetTopMakesFromBehaviorAsync(userId, TopMakesCount, ct);
        }

        // Enhance missing locations similarly
        if (dto.PreferredLocations.Count == 0)
        {
            dto.PreferredLocations = await GetTopLocationsFromBehaviorAsync(userId, TopLocationsCount, ct);
        }

        // Search patterns: top 5 most recent saved-search names
        dto.SearchPatterns = await _context.SavedSearches
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedDate)
            .Take(TopSearchPatternsCount)
            .Select(s => s.Name)
            .ToListAsync(ct);

        // Importance scores
        dto.PriceImportance = await ComputePriceImportanceAsync(userId, ct);
        dto.LocationImportance = await ComputeLocationImportanceAsync(userId, ct);
        dto.ConditionImportance = ComputeConditionImportance(entity);

        _cache.Set(cacheKey, dto, CacheTtl);
        return dto;
    }

    public async Task<PersonalizationFactorsDto> CalculatePersonalizationFactorsAsync(int userId, CancellationToken ct)
    {
        var cacheKey = $"user-personalization:{userId}";
        if (_cache.TryGetValue<PersonalizationFactorsDto>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var now = DateTime.UtcNow;
        var since30 = now.AddDays(-30);
        var since7 = now.AddDays(-7);

        var views30 = await _context.UserBoatViews
            .AsNoTracking()
            .CountAsync(v => v.UserId == userId && v.ViewedAt >= since30, ct);

        var views7 = await _context.UserBoatViews
            .AsNoTracking()
            .CountAsync(v => v.UserId == userId && v.ViewedAt >= since7, ct);

        var favoritesCount = await _context.UserFavorites
            .AsNoTracking()
            .CountAsync(f => f.UserId == userId, ct);

        var savedSearchesCount = await _context.SavedSearches
            .AsNoTracking()
            .CountAsync(s => s.UserId == userId && s.IsActive, ct);

        var prefsEntity = await _context.UserPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(up => up.UserId == userId, ct);

        var dto = new PersonalizationFactorsDto
        {
            UserBehaviorWeight = (decimal)Math.Tanh(views30 / 50.0) * 0.8m + 0.2m,
            SearchHistoryWeight = (decimal)Math.Tanh(savedSearchesCount / 10.0) * 0.5m + 0.2m,
            PreferenceWeight = prefsEntity != null ? 0.8m : 0.2m,
            // Constant baseline — the overall market-trend signal is user-invariant for now.
            // Could become adaptive later (e.g. weight up for users actively shopping a hot segment).
            MarketTrendsWeight = 0.5m,
            // Placeholder budget — we don't yet collect any social signals (followers,
            // shared favorites, broker referrals). When/if those land, weight becomes
            // a function of the user's social graph density.
            SocialSignalsWeight = 0.2m,
        };

        // Budget flexibility: pull last RecentViewWindow viewed prices, compute coefficient
        // of variation (stddev/mean). Higher variation = more flexible budget = lower
        // constraint factor. Constraint factor = 1 - cv (clamped 0..1).
        var recentViewedPrices = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.ViewedAt)
            .Take(RecentViewWindow)
            .Join(
                _context.BoatListings.AsNoTracking(),
                v => v.BoatListingId,
                b => b.Id,
                (v, b) => b.Price)
            .Where(p => p > 0)
            .ToListAsync(ct);

        if (recentViewedPrices.Count >= 2)
        {
            var mean = recentViewedPrices.Average();
            if (mean > 0)
            {
                var variance = recentViewedPrices.Sum(p => (double)((p - mean) * (p - mean))) / recentViewedPrices.Count;
                var stdDev = (decimal)Math.Sqrt(variance);
                var cv = stdDev / mean;
                dto.BudgetConstraintFactor = Clamp01(1m - cv);
            }
            else
            {
                dto.BudgetConstraintFactor = 0.5m;
            }
        }
        else
        {
            dto.BudgetConstraintFactor = 0.5m;
        }

        // Location preference factor: fewer unique cities across favorites = higher
        // preference (more committed to a region). Factor = 1 - (distinct/total).
        var favoriteCities = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _context.BoatListings.AsNoTracking(),
                f => f.BoatListingId,
                b => b.Id,
                (f, b) => b.City)
            .Where(c => c != null && c != "")
            .ToListAsync(ct);

        if (favoriteCities.Count > 0)
        {
            var distinctCount = favoriteCities.Distinct(StringComparer.OrdinalIgnoreCase).Count();
            dto.LocationPreferenceFactor = Clamp01(1m - ((decimal)distinctCount / favoriteCities.Count));
        }
        else
        {
            dto.LocationPreferenceFactor = 0.5m;
        }

        // Time sensitivity: ratio of 7d views to 30d views, scaled by 7 (because the
        // 7d window is 1/7 the size of the 30d window — ratio of 1.0 = perfectly
        // even, >1 = recent surge, <1 = cooling off). Tanh keeps it in 0..1.
        if (views7 > 0 && views30 > 0)
        {
            var ratio = (views7 / (double)views30) * 7.0;
            dto.TimeSensitivityFactor = (decimal)Math.Tanh(ratio);
        }
        else
        {
            dto.TimeSensitivityFactor = 0.3m;
        }

        // Preferred categories: top boat types by favorite frequency
        dto.PreferredCategories = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _context.BoatListings.AsNoTracking(),
                f => f.BoatListingId,
                b => b.Id,
                (f, b) => b.BoatType)
            .Where(t => t != null && t != "")
            .GroupBy(t => t!)
            .OrderByDescending(g => g.Count())
            .Take(TopCategoriesCount)
            .Select(g => g.Key)
            .ToListAsync(ct);

        // Avoided features: from explicit prefs entity
        dto.AvoidedFeatures = prefsEntity?.AvoidFeatures ?? new List<string>();

        // Seasonal preferences: months whose favorite-creation count exceeds
        // the uniform baseline (total/12). Surfaces "this user shops most in
        // March-May" type signals.
        dto.SeasonalPreferences = await ComputeSeasonalPreferencesAsync(userId, ct);

        // Interaction patterns: top 3 hour-buckets of viewing activity, mapped
        // to human-readable descriptors (e.g. "browses evenings").
        dto.InteractionPatterns = await ComputeInteractionPatternsAsync(userId, ct);

        // Custom rules from explicit preferences
        var customRules = new Dictionary<string, object>();
        if (prefsEntity is not null)
        {
            customRules["experience_level"] = MapExperienceLevel(prefsEntity.ExperienceLevel) ?? "unspecified";
            customRules["max_travel_distance_miles"] = prefsEntity.MaxTravelDistance;
            customRules["prefers_project_boats"] = prefsEntity.PrefersProjectBoats;
            customRules["prefers_new_boats"] = prefsEntity.PrefersNewBoats;
        }
        dto.CustomRules = customRules;

        dto.CreatedAt = prefsEntity?.LastUpdated ?? now;
        dto.UpdatedAt = now;

        _cache.Set(cacheKey, dto, CacheTtl);
        return dto;
    }

    // ---------- helpers ----------

    private async Task<List<string>> GetTopMakesFromBehaviorAsync(int userId, int count, CancellationToken ct)
    {
        var favoriteMakes = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _context.BoatListings.AsNoTracking(),
                f => f.BoatListingId,
                b => b.Id,
                (f, b) => b.Make)
            .Where(m => m != null && m != "")
            .ToListAsync(ct);

        var viewedMakes = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.ViewedAt)
            .Take(RecentViewWindow * 2)
            .Join(
                _context.BoatListings.AsNoTracking(),
                v => v.BoatListingId,
                b => b.Id,
                (v, b) => b.Make)
            .Where(m => m != null && m != "")
            .ToListAsync(ct);

        return favoriteMakes
            .Concat(viewedMakes)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .GroupBy(m => m!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Take(count)
            .Select(g => g.Key)
            .ToList();
    }

    private async Task<List<string>> GetTopLocationsFromBehaviorAsync(int userId, int count, CancellationToken ct)
    {
        var favoriteCities = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _context.BoatListings.AsNoTracking(),
                f => f.BoatListingId,
                b => b.Id,
                (f, b) => b.City)
            .Where(c => c != null && c != "")
            .ToListAsync(ct);

        var viewedCities = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.ViewedAt)
            .Take(RecentViewWindow * 2)
            .Join(
                _context.BoatListings.AsNoTracking(),
                v => v.BoatListingId,
                b => b.Id,
                (v, b) => b.City)
            .Where(c => c != null && c != "")
            .ToListAsync(ct);

        return favoriteCities
            .Concat(viewedCities)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .GroupBy(c => c!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Take(count)
            .Select(g => g.Key)
            .ToList();
    }

    private async Task<int?> ComputePriceImportanceAsync(int userId, CancellationToken ct)
    {
        var prices = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.ViewedAt)
            .Take(RecentViewWindow)
            .Join(
                _context.BoatListings.AsNoTracking(),
                v => v.BoatListingId,
                b => b.Id,
                (v, b) => b.Price)
            .Where(p => p > 0)
            .ToListAsync(ct);

        if (prices.Count < 3)
        {
            return null;
        }

        var sorted = prices.OrderBy(p => p).ToList();
        var median = Percentile(sorted, 0.5);
        if (median <= 0)
        {
            return null;
        }

        var deviations = prices
            .Select(p => Math.Abs(((double)p - median) / median))
            .OrderBy(d => d)
            .ToList();
        var band = Percentile(deviations, 0.9);
        var importance = (1.0 - Math.Min(1.0, band)) * 10.0;
        return Math.Clamp((int)Math.Round(importance), 1, 10);
    }

    private async Task<int?> ComputeLocationImportanceAsync(int userId, CancellationToken ct)
    {
        var distinctLocations = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Join(
                _context.BoatListings.AsNoTracking(),
                f => f.BoatListingId,
                b => b.Id,
                (f, b) => b.City)
            .Where(c => c != null && c != "")
            .Distinct()
            .CountAsync(ct);

        if (distinctLocations <= 0)
        {
            return null;
        }

        // 1 distinct → 10, 2 → 5, 3 → 3, 4 → 2, 5+ → 1+ (clamped)
        var importance = 10.0 / distinctLocations;
        return Math.Clamp((int)Math.Round(importance), 1, 10);
    }

    private static int? ComputeConditionImportance(SailNexus.Models.Common.UserPreferences? entity)
    {
        if (entity is null)
        {
            return null;
        }

        // RiskTolerance is 0-10. Low risk tolerance → high condition importance
        // (user wants well-maintained boats). Inverse mapping: 10 - tolerance.
        var risk = (double)entity.RiskTolerance;
        if (risk < 0)
        {
            risk = 0;
        }
        if (risk > 10)
        {
            risk = 10;
        }
        var importance = 10.0 - risk;
        return Math.Clamp((int)Math.Round(importance), 1, 10);
    }

    private async Task<List<string>> ComputeSeasonalPreferencesAsync(int userId, CancellationToken ct)
    {
        var months = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.CreatedDate.Month)
            .ToListAsync(ct);

        if (months.Count == 0)
        {
            return new List<string>();
        }

        var baseline = months.Count / 12.0;
        var monthNames = new[]
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December"
        };

        return months
            .GroupBy(m => m)
            .Where(g => g.Count() > baseline)
            .OrderByDescending(g => g.Count())
            .Select(g => monthNames[g.Key - 1])
            .ToList();
    }

    private async Task<List<string>> ComputeInteractionPatternsAsync(int userId, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddDays(-30);
        var hours = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId && v.ViewedAt >= since)
            .Select(v => v.ViewedAt.Hour)
            .ToListAsync(ct);

        if (hours.Count == 0)
        {
            return new List<string>();
        }

        var topHours = hours
            .GroupBy(h => HourBucket(h))
            .OrderByDescending(g => g.Count())
            .Take(3)
            .Select(g => g.Key)
            .Distinct()
            .ToList();

        var patterns = topHours
            .Select(b => $"browses {b}")
            .ToList();

        // Weekend vs. weekday split (separate signal — included if dominant).
        var since30 = DateTime.UtcNow.AddDays(-30);
        var dayOfWeekData = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => v.UserId == userId && v.ViewedAt >= since30)
            .Select(v => v.ViewedAt.DayOfWeek)
            .ToListAsync(ct);

        if (dayOfWeekData.Count > 0)
        {
            var weekendShare = dayOfWeekData.Count(d => d == DayOfWeek.Saturday || d == DayOfWeek.Sunday)
                / (double)dayOfWeekData.Count;
            if (weekendShare >= 0.5)
            {
                patterns.Add("weekend viewer");
            }
            else if (weekendShare <= 0.15)
            {
                patterns.Add("weekday viewer");
            }
        }

        return patterns;
    }

    private static string HourBucket(int hour) => hour switch
    {
        >= 5 and < 12 => "mornings",
        >= 12 and < 17 => "afternoons",
        >= 17 and < 22 => "evenings",
        _ => "late nights",
    };

    private static string? MapExperienceLevel(int level) => level switch
    {
        0 => "beginner",
        1 => "intermediate",
        2 => "advanced",
        3 => "expert",
        _ => null,
    };

    private static decimal Clamp01(decimal value)
    {
        if (value < 0m) return 0m;
        if (value > 1m) return 1m;
        return value;
    }

    /// <summary>
    /// Linear-interpolated percentile on a pre-sorted list. Returns 0 for an
    /// empty list (callers gate on count first). p in [0,1].
    /// </summary>
    private static double Percentile(IReadOnlyList<decimal> sortedValues, double p)
    {
        if (sortedValues.Count == 0) return 0;
        if (sortedValues.Count == 1) return (double)sortedValues[0];
        var rank = p * (sortedValues.Count - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        var weight = rank - lower;
        return (double)sortedValues[lower] * (1 - weight) + (double)sortedValues[upper] * weight;
    }

    private static double Percentile(IReadOnlyList<double> sortedValues, double p)
    {
        if (sortedValues.Count == 0) return 0;
        if (sortedValues.Count == 1) return sortedValues[0];
        var rank = p * (sortedValues.Count - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        var weight = rank - lower;
        return sortedValues[lower] * (1 - weight) + sortedValues[upper] * weight;
    }
}
