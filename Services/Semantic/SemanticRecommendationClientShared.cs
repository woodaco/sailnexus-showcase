using System.Text.Json;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Shared JSON helpers + mapping for the four narrow semantic
/// recommendation clients. T-0688 carve-out from the legacy partial
/// <c>SemanticRecommendationClient.EmbeddingsAndCollab.cs</c>'s
/// <c>MapPreferences</c> + the per-partial <c>JsonOptions</c>.
/// </summary>
internal static class SemanticRecommendationClientShared
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public static object MapPreferences(RecommendationPreferencesDto prefs)
    {
        return new
        {
            price_range = new { min = prefs.BudgetMin, max = prefs.BudgetMax },
            year_range = new { min = prefs.MinYear, max = prefs.MaxYear },
            length_range = new { min = prefs.MinLength, max = prefs.MaxLength },
            preferred_makes = prefs.PreferredMakes,
            preferred_types = prefs.PreferredBoatTypes,
            preferred_locations = prefs.PreferredLocations,
            required_features = prefs.RequiredFeatures,
            exclusions = prefs.Exclusions,
            experience_level = prefs.ExperienceLevel,
            intended_use = prefs.IntendedUse
        };
    }
}
