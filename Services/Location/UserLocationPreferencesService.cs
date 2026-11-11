using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using System.Text.Json;

namespace SailNexus.Services.Location;

/// <summary>
/// Reads / writes the per-user location preference row. Replaces the
/// Preferences partial of the old LocationIntelligenceService god-class
/// (T-0688).
/// </summary>
public class UserLocationPreferencesService : IUserLocationPreferencesService
{
    private readonly SailboatNexusContext _context;

    public UserLocationPreferencesService(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<UserLocationPreferencesDto> GetUserLocationPreferencesAsync(int userId)
    {
        var preferences = await _context.UserLocationPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (preferences == null)
        {
            return new UserLocationPreferencesDto
            {
                MaxTravelDistance = 500,
                TravelBudget = 2000,
                PreferCoastal = true,
                PreferFreshwater = false,
                PreferMajorMarinas = true,
                AvoidHurricaneZones = false,
                PreferNearAirports = false,
                WillingToFly = true,
                PreferDrivable = true,
                ConsiderShipping = false,
                MaxFlightCost = 500
            };
        }

        return new UserLocationPreferencesDto
        {
            HomeLatitude = preferences.HomeLatitude,
            HomeLongitude = preferences.HomeLongitude,
            HomeCity = preferences.HomeCity,
            HomeState = preferences.HomeState,
            HomeCountry = preferences.HomeCountry,
            MaxTravelDistance = preferences.MaxTravelDistance,
            TravelBudget = preferences.TravelBudget,
            PreferCoastal = preferences.PreferCoastal,
            PreferFreshwater = preferences.PreferFreshwater,
            PreferMajorMarinas = preferences.PreferMajorMarinas,
            AvoidHurricaneZones = preferences.AvoidHurricaneZones,
            PreferNearAirports = preferences.PreferNearAirports,
            PreferredStates = ParseJsonArray(preferences.PreferredStates),
            AvoidStates = ParseJsonArray(preferences.AvoidStates),
            PreferredRegions = ParseJsonArray(preferences.PreferredRegions),
            WillingToFly = preferences.WillingToFly,
            PreferDrivable = preferences.PreferDrivable,
            ConsiderShipping = preferences.ConsiderShipping,
            MaxFlightCost = preferences.MaxFlightCost
        };
    }

    public async Task<UserLocationPreferencesDto> UpdateUserLocationPreferencesAsync(int userId, UserLocationPreferencesDto dto)
    {
        var preferences = await _context.UserLocationPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (preferences == null)
        {
            preferences = new Models.LocationIntelligence.UserLocationPreferences
            {
                UserId = userId,
                CreatedDate = DateTime.UtcNow
            };
            _context.UserLocationPreferences.Add(preferences);
        }

        // Update from DTO
        preferences.HomeLatitude = dto.HomeLatitude;
        preferences.HomeLongitude = dto.HomeLongitude;
        preferences.HomeCity = dto.HomeCity;
        preferences.HomeState = dto.HomeState;
        preferences.HomeCountry = dto.HomeCountry;
        preferences.MaxTravelDistance = dto.MaxTravelDistance;
        preferences.TravelBudget = dto.TravelBudget;
        preferences.PreferCoastal = dto.PreferCoastal;
        preferences.PreferFreshwater = dto.PreferFreshwater;
        preferences.PreferMajorMarinas = dto.PreferMajorMarinas;
        preferences.AvoidHurricaneZones = dto.AvoidHurricaneZones;
        preferences.PreferNearAirports = dto.PreferNearAirports;
        preferences.PreferredStates = JsonSerializer.Serialize(dto.PreferredStates);
        preferences.AvoidStates = JsonSerializer.Serialize(dto.AvoidStates);
        preferences.PreferredRegions = JsonSerializer.Serialize(dto.PreferredRegions);
        preferences.WillingToFly = dto.WillingToFly;
        preferences.PreferDrivable = dto.PreferDrivable;
        preferences.ConsiderShipping = dto.ConsiderShipping;
        preferences.MaxFlightCost = dto.MaxFlightCost;
        preferences.LastUpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return dto;
    }

    private static List<string> ParseJsonArray(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
