using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;

/// <summary>
/// Reads and writes the per-user location preference row (home location,
/// travel budget, preferred / avoided states, etc.). Split out of the old
/// ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.Preferences.cs) by T-0688.
/// </summary>
public interface IUserLocationPreferencesService
{
    Task<UserLocationPreferencesDto> GetUserLocationPreferencesAsync(int userId);

    Task<UserLocationPreferencesDto> UpdateUserLocationPreferencesAsync(int userId, UserLocationPreferencesDto preferences);
}
