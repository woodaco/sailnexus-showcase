// IUserPreferencesManager implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns the
// user-preference CRUD path and the user-interaction tracking write path,
// which feeds the per-favorite preference-learning helper.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class UserPreferencesManager : IUserPreferencesManager
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly RecommendationDealHelpers _dealHelpers;
    private readonly ILogger<UserPreferencesManager> _logger;

    public UserPreferencesManager(
        SailboatNexusContext context,
        IUserService userService,
        RecommendationDealHelpers dealHelpers,
        ILogger<UserPreferencesManager> logger)
    {
        _context = context;
        _userService = userService;
        _dealHelpers = dealHelpers;
        _logger = logger;
    }

    public async Task TrackUserInteractionAsync(string userId, Models.Analytics.UserInteraction interaction, CancellationToken cancellationToken = default)
    {
        try
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);

            var userInteraction = new Models.Analytics.UserInteraction
            {
                UserId = internalUserId,
                BoatListingId = interaction.BoatId,
                InteractionType = interaction.InteractionType,
                Details = JsonSerializer.Serialize(interaction.Properties),
                Properties = JsonSerializer.Serialize(interaction.Properties),
                InteractionDate = interaction.InteractionDate,
                IpAddress = interaction.IpAddress,
                UserAgent = interaction.UserAgent,
                BoatId = interaction.BoatId
            };

            _context.UserInteractions.Add(userInteraction);
            await _context.SaveChangesAsync(cancellationToken);

            await _dealHelpers.UpdatePreferencesFromInteractionAsync(userId, userInteraction, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking user interaction for user {UserId}", userId);
            throw;
        }
    }

    public async Task<UserPreferences> GetUserPreferencesAsync(string userId, CancellationToken cancellationToken = default)
    {
        var internalUserId = await _userService.GetUserIdAsync(userId);

        try
        {
            var preferencesEntity = await _context.UserPreferences
                .FirstOrDefaultAsync(up => up.UserId == internalUserId, cancellationToken);

            if (preferencesEntity == null)
            {
                return new UserPreferences
                {
                    UserId = internalUserId,
                    ExperienceLevel = 5,
                    RiskTolerance = 5,
                    MaxTravelDistance = 500,
                    LastUpdated = DateTime.UtcNow
                };
            }

            return preferencesEntity;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user preferences for user {UserId}", userId);
            return new UserPreferences { UserId = internalUserId };
        }
    }

    public async Task UpdateUserPreferencesAsync(string userId, UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        try
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);

            preferences.LastUpdated = DateTime.UtcNow;

            var existingPreferences = await _context.UserPreferences
                .FirstOrDefaultAsync(up => up.UserId == internalUserId, cancellationToken);

            if (existingPreferences != null)
            {
                existingPreferences.PreferredMinPrice = preferences.PreferredMinPrice;
                existingPreferences.PreferredMaxPrice = preferences.PreferredMaxPrice;
                existingPreferences.PreferredMinLength = preferences.PreferredMinLength;
                existingPreferences.PreferredMaxLength = preferences.PreferredMaxLength;
                existingPreferences.PreferredMakes = preferences.PreferredMakes;
                existingPreferences.PreferredLocations = preferences.PreferredLocations;
                existingPreferences.RequiredFeatures = preferences.RequiredFeatures;
                existingPreferences.AvoidFeatures = preferences.AvoidFeatures;
                existingPreferences.PreferredBoatTypes = preferences.PreferredBoatTypes;
                existingPreferences.FeatureWeights = preferences.FeatureWeights;
                existingPreferences.IntendedUse = preferences.IntendedUse;
                existingPreferences.ExperienceLevel = preferences.ExperienceLevel;
                existingPreferences.RiskTolerance = preferences.RiskTolerance;
                existingPreferences.PrefersNewBoats = preferences.PrefersNewBoats;
                existingPreferences.PrefersProjectBoats = preferences.PrefersProjectBoats;
                existingPreferences.MaxTravelDistance = preferences.MaxTravelDistance;
                existingPreferences.LastUpdated = DateTime.UtcNow;
            }
            else
            {
                _context.UserPreferences.Add(preferences);
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user preferences for user {UserId}", userId);
            throw;
        }
    }
}
