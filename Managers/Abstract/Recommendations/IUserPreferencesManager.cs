// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns user-preference CRUD and the user-interaction
// tracking write path (which feeds revealed-preference learning).

using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IUserPreferencesManager
{
    Task TrackUserInteractionAsync(
        string userId,
        Models.Analytics.UserInteraction interaction,
        CancellationToken cancellationToken = default);

    Task<UserPreferences> GetUserPreferencesAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task UpdateUserPreferencesAsync(
        string userId,
        UserPreferences preferences,
        CancellationToken cancellationToken = default);
}
