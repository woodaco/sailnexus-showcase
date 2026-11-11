using SailNexus.Models.Listings;

namespace SailNexus.Services.Location;

/// <summary>
/// Single source of truth for formatting a BoatListing's human-readable location.
///
/// Prefers the normalized Marina relationship when loaded, falls back to the
/// legacy City/State/Country columns. Returns <c>null</c> (not an empty string
/// and not <c>", , "</c>) when no location data is available, so consumers can
/// use simple null/empty checks to decide whether to render the location at all.
/// </summary>
public static class BoatLocationFormatter
{
    public static string? Format(BoatListing? listing)
    {
        if (listing is null)
            return null;

        // Prefer normalized Marina location when available.
        if (listing.Marina is not null)
        {
            var marinaLocation = JoinNonEmpty(listing.Marina.City, listing.Marina.State);
            if (!string.IsNullOrWhiteSpace(marinaLocation))
                return marinaLocation;
        }

        // Fall back to the legacy denormalized columns.
        return JoinNonEmpty(listing.City, listing.State, listing.Country);
    }

    public static string? Format(string? city, string? state, string? country = null)
        => JoinNonEmpty(city, state, country);

    private const string Separator = ", ";

    private static string? JoinNonEmpty(params string?[] parts)
    {
        var trimmed = parts
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim());

        var joined = string.Join(Separator, trimmed);
        return string.IsNullOrEmpty(joined) ? null : joined;
    }
}
