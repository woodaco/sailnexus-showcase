using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Users;

/// <summary>
/// Aggregates explicit user preferences (UserPreferences entity) with implicit
/// behavioral signals (UserFavorite, UserBoatView, SavedSearch) into hydrated
/// DTOs consumable by the semantic recommendation pipeline.
///
/// All results are cached per-user for 5 minutes via IMemoryCache because user
/// behavior changes slowly relative to recommendation request frequency.
/// </summary>
public interface IUserPreferenceAggregationService
{
    /// <summary>
    /// Returns a hydrated <see cref="RecommendationPreferencesDto"/> for the user. If the
    /// explicit preference entity is missing some lists (e.g. PreferredMakes),
    /// those gaps are filled from behavioral data so downstream consumers
    /// always see a populated profile.
    /// </summary>
    Task<RecommendationPreferencesDto> GetUserPreferencesAsync(int userId, CancellationToken ct);

    Task<PersonalizationFactorsDto> CalculatePersonalizationFactorsAsync(int userId, CancellationToken ct);
}
