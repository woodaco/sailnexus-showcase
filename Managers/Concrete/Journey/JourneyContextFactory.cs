using SailNexus.DTOs.Journey;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Journey;

/// <summary>
/// Helpers for projecting <see cref="BoatListing"/> rows into the lightweight
/// <see cref="JourneyBoatContext"/> and <see cref="JourneyEventLocation"/> shapes
/// used on the voyage timeline. Kept pure so it can be called inside EF
/// projections or from in-memory builders after a query has materialized.
/// </summary>
public static class JourneyContextFactory
{
    /// <summary>
    /// Build a boat context from a loaded listing. Returns <c>null</c> when the
    /// listing reference is null.
    /// </summary>
    public static JourneyBoatContext? BoatContextFrom(BoatListing? listing)
    {
        if (listing is null)
        {
            return null;
        }

        return new JourneyBoatContext
        {
            BoatListingId = listing.Id,
            Title = listing.Title,
            Make = listing.Make,
            Model = listing.Model,
            Year = listing.Year,
            LengthFeet = listing.LengthOverall,
            Price = listing.Price,
            Currency = listing.Currency,
            ThumbnailUrl = listing.MainImageUrl,
        };
    }

    /// <summary>
    /// Build a location from a loaded listing. Prefers the <see cref="Marina"/> nav
    /// property when present (it has guaranteed coordinates) and falls back to the
    /// legacy <c>Latitude</c>/<c>Longitude</c>/<c>City</c>/<c>State</c> columns on
    /// the listing itself. Returns <c>null</c> when there is no geographic signal
    /// at all — callers should treat that as "no waypoint on the globe".
    /// </summary>
    public static JourneyEventLocation? LocationFrom(BoatListing? listing)
    {
        if (listing is null)
        {
            return null;
        }

        var marina = listing.Marina;
        double? lat = null;
        double? lng = null;
        string? marinaName = null;
        string? city = null;
        string? state = null;
        string? country = null;

        if (marina is not null)
        {
            lat = (double)marina.Latitude;
            lng = (double)marina.Longitude;
            marinaName = marina.Name;
            city = marina.City;
            state = marina.State;
            country = marina.Country;
        }
        else if (listing.Latitude.HasValue && listing.Longitude.HasValue)
        {
            lat = (double)listing.Latitude.Value;
            lng = (double)listing.Longitude.Value;
        }

        // Fall back to legacy listing columns when the marina didn't supply a part.
        city ??= listing.City;
        state ??= listing.State;
        country ??= listing.Country;

        // No geo signal at all → bail out so the event simply has no waypoint.
        if (lat is null && lng is null && city is null && state is null && country is null && marinaName is null)
        {
            return null;
        }

        return new JourneyEventLocation
        {
            Latitude = lat,
            Longitude = lng,
            MarinaName = marinaName,
            City = city,
            State = state,
            Country = country,
            DisplayName = BuildDisplayName(marinaName, city, state, country),
        };
    }

    private static string? BuildDisplayName(string? marinaName, string? city, string? state, string? country)
    {
        if (!string.IsNullOrWhiteSpace(marinaName))
        {
            return !string.IsNullOrWhiteSpace(city) ? $"{marinaName}, {city}" : marinaName;
        }

        var parts = new[] { city, state, country }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToArray();
        return parts.Length == 0 ? null : string.Join(", ", parts);
    }
}
